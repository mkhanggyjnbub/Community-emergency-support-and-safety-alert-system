using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using StackExchange.Redis;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisCommentRateLimitStore : ICommentRateLimitStore
{
    private const string DefaultInstanceName = "sos";
    private const string KeySuffix = "comment:v2";
    private const int LeaseSeconds = 30;

    internal const string ReserveScript = """
        local serverTime = redis.call('TIME')
        local now = tonumber(serverTime[1]) * 1000 + math.floor(tonumber(serverTime[2]) / 1000)
        local window = tonumber(ARGV[3])
        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - window)
        redis.call('ZREMRANGEBYSCORE', KEYS[5], '-inf', now - tonumber(ARGV[7]))
        redis.call('ZREMRANGEBYSCORE', KEYS[6], '-inf', now - tonumber(ARGV[9]))
        local blocked = redis.call('PTTL', KEYS[4])
        if blocked > 0 then return {1, blocked} end
        -- Retrying an ambiguous reserve with the same id is idempotent.
        local pending = redis.call('GET', KEYS[2])
        if pending then
            if pending == ARGV[1] then return {0, 0} end
            return {1, 1000}
        end
        local retryAfter = 0
        local targetRetryAfter = 0
        local latest = redis.call('ZREVRANGE', KEYS[1], 0, 0, 'WITHSCORES')
        if #latest > 0 then retryAfter = math.max(0, tonumber(latest[2]) + tonumber(ARGV[2]) - now) end
        if redis.call('ZCARD', KEYS[1]) >= tonumber(ARGV[4]) then
            local oldest = redis.call('ZRANGE', KEYS[1], 0, 0, 'WITHSCORES')
            retryAfter = math.max(retryAfter, tonumber(oldest[2]) + window - now)
        end
        if redis.call('ZCARD', KEYS[5]) >= tonumber(ARGV[8]) then
            local oldest = redis.call('ZRANGE', KEYS[5], 0, 0, 'WITHSCORES')
            retryAfter = math.max(retryAfter, tonumber(oldest[2]) + tonumber(ARGV[7]) - now)
        end
        if redis.call('ZCARD', KEYS[6]) >= tonumber(ARGV[10]) then
            local oldest = redis.call('ZRANGE', KEYS[6], 0, 0, 'WITHSCORES')
            targetRetryAfter = math.max(0, tonumber(oldest[2]) + tonumber(ARGV[9]) - now)
        end
        if retryAfter > 0 then
            retryAfter = math.min(retryAfter, tonumber(ARGV[5]))
            redis.call('SET', KEYS[4], '1', 'PX', retryAfter)
            return {1, retryAfter}
        end
        if targetRetryAfter > 0 then
            return {1, math.min(targetRetryAfter, tonumber(ARGV[5]))}
        end
        if redis.call('EXISTS', KEYS[3]) == 1 then
            return {2, math.max(1, redis.call('PTTL', KEYS[3]))}
        end
        redis.call('SET', KEYS[2], ARGV[1], 'PX', ARGV[6])
        return {0, 0}
        """;

    internal const string RenewScript = """
        if redis.call('GET', KEYS[1]) ~= ARGV[1] then return 0 end
        redis.call('PEXPIRE', KEYS[1], ARGV[2])
        return 1
        """;

    internal const string CompleteScript = """
        -- A response may be lost after Redis executed the first completion.
        if redis.call('ZSCORE', KEYS[1], ARGV[1])
            or redis.call('ZSCORE', KEYS[4], ARGV[1])
            or redis.call('ZSCORE', KEYS[5], ARGV[1])
            or redis.call('GET', KEYS[3]) == ARGV[1] then return 2 end
        local owner = redis.call('GET', KEYS[2])
        local serverTime = redis.call('TIME')
        local now = tonumber(serverTime[1]) * 1000 + math.floor(tonumber(serverTime[2]) / 1000)
        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - tonumber(ARGV[2]))
        redis.call('ZREMRANGEBYSCORE', KEYS[4], '-inf', now - tonumber(ARGV[4]))
        redis.call('ZREMRANGEBYSCORE', KEYS[5], '-inf', now - tonumber(ARGV[5]))
        redis.call('ZADD', KEYS[1], now, ARGV[1])
        redis.call('ZADD', KEYS[4], now, ARGV[1])
        redis.call('ZADD', KEYS[5], now, ARGV[1])
        redis.call('PEXPIRE', KEYS[1], ARGV[2])
        redis.call('PEXPIRE', KEYS[4], ARGV[4])
        redis.call('PEXPIRE', KEYS[5], ARGV[5])
        redis.call('SET', KEYS[3], ARGV[1], 'PX', ARGV[3])
        -- A newer reservation may only exist because this committed success was not yet visible.
        -- Invalidate it so the caller must reserve again against the corrected quota/cooldown.
        if owner then redis.call('DEL', KEYS[2]) end
        return owner == ARGV[1] and 1 or 3
        """;

    internal const string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then redis.call('DEL', KEYS[1]) end
        return 1
        """;

    private readonly IConnectionMultiplexer _connection;
    private readonly ILogger<RedisCommentRateLimitStore> _logger;
    private readonly string _keyPrefix;
    private readonly int _transientRetryCount;
    private readonly TimeSpan _transientRetryDelay;

    public RedisCommentRateLimitStore(
        IConnectionMultiplexer connection,
        ILogger<RedisCommentRateLimitStore> logger,
        IOptions<RedisOptions>? options = null)
    {
        _connection = connection;
        _logger = logger;
        var settings = options?.Value ?? new RedisOptions();
        _keyPrefix = $"{NormalizeInstanceName(settings.InstanceName)}:{KeySuffix}";
        _transientRetryCount = settings.TransientRetryCount;
        _transientRetryDelay = TimeSpan.FromMilliseconds(settings.TransientRetryDelayMilliseconds);
    }

    public async Task<CommentRateLimitResult> TryReserveAsync(
        CommentRateLimitRequest request, CancellationToken cancellationToken = default)
    {
        var reservationId = Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture);
        var keys = CreateKeys(request);
        var stopwatch = Stopwatch.StartNew();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = (RedisResult[]?)await _connection.GetDatabase().ScriptEvaluateAsync(
                    ReserveScript, [keys.UserKey, keys.PendingKey, keys.DuplicateKey, keys.BlockKey,
                        keys.DailyKey, keys.TargetKey],
                    [reservationId, ToMilliseconds(request.CooldownSeconds), ToMilliseconds(request.ShortTermWindowSeconds),
                        request.ShortTermLimit, ToMilliseconds(request.MaxRetryAfterSeconds), ToMilliseconds(LeaseSeconds),
                        ToMilliseconds(request.DailyWindowSeconds), request.DailyLimit,
                        ToMilliseconds(request.PerTargetWindowSeconds), request.PerTargetLimit]);
                if (result is not { Length: >= 2 }) throw new RedisException("Invalid comment rate-limit result.");
                var outcome = (int)(long)result[0];
                var retryAfter = MillisecondsToSeconds((long)result[1]);
                var response = outcome switch
                {
                    0 => new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: new CommentRateLimitReservation(
                        keys.UserKey.ToString(), keys.PendingKey.ToString(), keys.DuplicateKey.ToString(), reservationId,
                        request.ShortTermWindowSeconds, request.DuplicateWindowSeconds,
                        keys.DailyKey.ToString(), keys.TargetKey.ToString(),
                        request.DailyWindowSeconds, request.PerTargetWindowSeconds)),
                    1 => new CommentRateLimitResult(CommentRateLimitOutcome.RateLimited, retryAfter),
                    2 => new CommentRateLimitResult(CommentRateLimitOutcome.Duplicate, retryAfter),
                    _ => throw new RedisException("Unknown comment rate-limit outcome.")
                };
                _logger.LogDebug(
                    "Redis comment reserve completed with {Outcome} in {ElapsedMilliseconds} ms after {AttemptCount} attempt(s).",
                    response.Outcome, stopwatch.ElapsedMilliseconds, attempt + 1);
                return response;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) when (IsTransient(exception) && attempt < _transientRetryCount)
            {
                LogFailure("reserve", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: true);
                await Task.Delay(_transientRetryDelay, cancellationToken);
            }
            catch (Exception exception)
            {
                LogFailure("reserve", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: false);
                return new(CommentRateLimitOutcome.Unavailable);
            }
        }
    }

    public async Task<CommentRateLimitRenewalResult> RenewAsync(
        CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var renewed = (long)await _connection.GetDatabase().ScriptEvaluateAsync(
                RenewScript, [reservation.PendingKey], [reservation.ReservationId, ToMilliseconds(LeaseSeconds)]) == 1;
            var outcome = renewed ? CommentRateLimitRenewalOutcome.Renewed : CommentRateLimitRenewalOutcome.LeaseLost;
            _logger.LogDebug("Redis comment renew completed with {Outcome} in {ElapsedMilliseconds} ms.",
                outcome, stopwatch.ElapsedMilliseconds);
            return new(outcome);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            LogFailure("renew", exception, 1, stopwatch.ElapsedMilliseconds, willRetry: false);
            return new(CommentRateLimitRenewalOutcome.TemporarilyUnavailable);
        }
    }

    public async Task<CommentRateLimitCompletionResult> CompleteAsync(
        CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = (long)await _connection.GetDatabase().ScriptEvaluateAsync(
                    CompleteScript, [reservation.UserKey, reservation.PendingKey, reservation.DuplicateKey,
                        reservation.DailyKey, reservation.TargetKey],
                    [reservation.ReservationId, ToMilliseconds(reservation.WindowSeconds),
                        ToMilliseconds(reservation.DuplicateWindowSeconds),
                        ToMilliseconds(reservation.DailyWindowSeconds),
                        ToMilliseconds(reservation.PerTargetWindowSeconds)]);
                var outcome = result switch
                {
                    1 or 3 => CommentRateLimitCompletionOutcome.Completed,
                    2 => CommentRateLimitCompletionOutcome.AlreadyCompleted,
                    _ => throw new RedisException("Invalid comment completion result.")
                };
                if (result == 3)
                    _logger.LogWarning(
                        "Redis comment completion recovered after its original lease was no longer present; " +
                        "any conflicting reservation was invalidated.");
                _logger.LogDebug(
                    "Redis comment complete finished with {Outcome} in {ElapsedMilliseconds} ms after {AttemptCount} attempt(s).",
                    outcome, stopwatch.ElapsedMilliseconds, attempt + 1);
                return new(outcome);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) when (IsTransient(exception) && attempt < _transientRetryCount)
            {
                LogFailure("complete", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: true);
                await Task.Delay(_transientRetryDelay, cancellationToken);
            }
            catch (Exception exception)
            {
                LogFailure("complete", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: false);
                return new(CommentRateLimitCompletionOutcome.TemporarilyUnavailable);
            }
        }
    }

    public async Task ReleaseAsync(
        CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _connection.GetDatabase().ScriptEvaluateAsync(
                    ReleaseScript, [reservation.PendingKey], [reservation.ReservationId]);
                _logger.LogDebug("Redis comment release completed in {ElapsedMilliseconds} ms after {AttemptCount} attempt(s).",
                    stopwatch.ElapsedMilliseconds, attempt + 1);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) when (IsTransient(exception) && attempt < _transientRetryCount)
            {
                LogFailure("release", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: true);
                await Task.Delay(_transientRetryDelay, cancellationToken);
            }
            catch (Exception exception)
            {
                LogFailure("release", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: false);
                _logger.LogWarning("The Redis comment reservation release will rely on lease expiry.");
                return;
            }
        }
    }

    public async Task<bool> RemoveDuplicateAsync(
        Guid userId,
        string targetType,
        Guid targetId,
        string contentHash,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _connection.GetDatabase().KeyDeleteAsync(
                    CreateDuplicateKey(userId, targetType, targetId, contentHash));
                _logger.LogDebug(
                    "Redis comment duplicate key removal completed in {ElapsedMilliseconds} ms after {AttemptCount} attempt(s).",
                    stopwatch.ElapsedMilliseconds, attempt + 1);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) when (IsTransient(exception) && attempt < _transientRetryCount)
            {
                LogFailure("duplicate key removal", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: true);
                await Task.Delay(_transientRetryDelay, cancellationToken);
            }
            catch (Exception exception)
            {
                LogFailure("duplicate key removal", exception, attempt + 1, stopwatch.ElapsedMilliseconds, willRetry: false);
                return false;
            }
        }
    }

    private (RedisKey UserKey, RedisKey PendingKey, RedisKey DuplicateKey, RedisKey BlockKey,
        RedisKey DailyKey, RedisKey TargetKey) CreateKeys(
        CommentRateLimitRequest request)
    {
        var userNamespace = $"{_keyPrefix}:{{{request.UserId:N}}}";
        return ($"{userNamespace}:success", $"{userNamespace}:pending",
            CreateDuplicateKey(request.UserId, request.TargetType, request.TargetId, request.ContentHash),
            $"{userNamespace}:blocked", $"{userNamespace}:daily",
            $"{userNamespace}:target:{request.TargetType}:{request.TargetId:N}");
    }

    private RedisKey CreateDuplicateKey(Guid userId, string targetType, Guid targetId, string contentHash) =>
        $"{_keyPrefix}:{{{userId:N}}}:duplicate:{targetType}:{targetId:N}:{contentHash}";

    private void LogFailure(
        string operation, Exception exception, int attempt, long elapsedMilliseconds, bool willRetry)
    {
        var failureKind = exception switch
        {
            RedisTimeoutException => "timeout",
            RedisConnectionException => "connection",
            SocketException => "socket",
            IOException => "io",
            RedisServerException => "server",
            _ => "unexpected"
        };
        _logger.LogError(
            "Redis comment {Operation} failed. FailureKind={FailureKind}, ExceptionType={ExceptionType}, " +
            "IsConnected={IsConnected}, Attempt={Attempt}, ElapsedMilliseconds={ElapsedMilliseconds}, WillRetry={WillRetry}, TraceId={TraceId}.",
            operation, failureKind, exception.GetType().Name, _connection.IsConnected, attempt,
            elapsedMilliseconds, willRetry, Activity.Current?.TraceId.ToString() ?? "none");
    }

    private static bool IsTransient(Exception exception) => exception switch
    {
        RedisConnectionException or RedisTimeoutException or SocketException or IOException => true,
        RedisServerException server =>
            server.Message.StartsWith("LOADING", StringComparison.OrdinalIgnoreCase)
            || server.Message.StartsWith("READONLY", StringComparison.OrdinalIgnoreCase)
            || server.Message.StartsWith("TRYAGAIN", StringComparison.OrdinalIgnoreCase)
            || server.Message.StartsWith("CLUSTERDOWN", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    private static string NormalizeInstanceName(string? value)
    {
        var normalized = string.IsNullOrWhiteSpace(value) ? DefaultInstanceName : value.Trim().Trim(':');
        return normalized.Length == 0 ? DefaultInstanceName : normalized;
    }

    private static long ToMilliseconds(int seconds) => checked((long)seconds * 1000L);
    private static int MillisecondsToSeconds(long milliseconds) => Math.Max(1, (int)Math.Ceiling(milliseconds / 1000d));
}
