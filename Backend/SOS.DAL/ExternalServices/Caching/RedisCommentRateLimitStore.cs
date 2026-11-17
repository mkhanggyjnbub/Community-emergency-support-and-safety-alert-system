using System.Globalization;
using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;
using StackExchange.Redis;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisCommentRateLimitStore : ICommentRateLimitStore
{
    // Version keys so the previous 10-minute/day counters cannot prolong the new policy.
    private const string KeyPrefix = "sos:comment:v2";
    private const int LeaseSeconds = 30;

    internal const string ReserveScript = """
        local serverTime = redis.call('TIME')
        local now = tonumber(serverTime[1]) * 1000 + math.floor(tonumber(serverTime[2]) / 1000)
        local window = tonumber(ARGV[3])
        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - window)
        -- Read an existing deadline without extending it on early retries.
        local blocked = redis.call('PTTL', KEYS[4])
        if blocked > 0 then return {1, blocked} end
        -- Pending work is not a success. Poll without modifying its lease.
        if redis.call('EXISTS', KEYS[2]) == 1 then return {1, 1000} end
        local retryAfter = 0
        local latest = redis.call('ZREVRANGE', KEYS[1], 0, 0, 'WITHSCORES')
        if #latest > 0 then retryAfter = math.max(0, tonumber(latest[2]) + tonumber(ARGV[2]) - now) end
        if redis.call('ZCARD', KEYS[1]) >= tonumber(ARGV[4]) then
            local oldest = redis.call('ZRANGE', KEYS[1], 0, 0, 'WITHSCORES')
            retryAfter = math.max(retryAfter, tonumber(oldest[2]) + window - now)
        end
        if retryAfter > 0 then
            -- A bounded retry checkpoint never discards the strict rolling-window quota.
            retryAfter = math.min(retryAfter, tonumber(ARGV[5]))
            redis.call('SET', KEYS[4], '1', 'PX', retryAfter)
            return {1, retryAfter}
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
        if redis.call('GET', KEYS[2]) ~= ARGV[1] then return 0 end
        local serverTime = redis.call('TIME')
        local now = tonumber(serverTime[1]) * 1000 + math.floor(tonumber(serverTime[2]) / 1000)
        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - tonumber(ARGV[2]))
        redis.call('ZADD', KEYS[1], now, ARGV[1])
        redis.call('PEXPIRE', KEYS[1], ARGV[2])
        redis.call('SET', KEYS[3], ARGV[1], 'PX', ARGV[3])
        redis.call('DEL', KEYS[2])
        return 1
        """;

    internal const string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then redis.call('DEL', KEYS[1]) end
        return 1
        """;

    private readonly IConnectionMultiplexer _connection;
    private readonly ILogger<RedisCommentRateLimitStore> _logger;

    public RedisCommentRateLimitStore(IConnectionMultiplexer connection, ILogger<RedisCommentRateLimitStore> logger)
    {
        _connection = connection;
        _logger = logger;
    }

    public async Task<CommentRateLimitResult> TryReserveAsync(
        CommentRateLimitRequest request, CancellationToken cancellationToken = default)
    {
        var reservationId = Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture);
        var keys = CreateKeys(request);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = (RedisResult[]?)await _connection.GetDatabase().ScriptEvaluateAsync(
                ReserveScript, [keys.UserKey, keys.PendingKey, keys.DuplicateKey, keys.BlockKey],
                [reservationId, ToMilliseconds(request.CooldownSeconds), ToMilliseconds(request.ShortTermWindowSeconds),
                    request.ShortTermLimit, ToMilliseconds(request.MaxRetryAfterSeconds), ToMilliseconds(LeaseSeconds)]);
            // Return acquired reservations even after cancellation so the service can release them.
            if (result is not { Length: >= 2 }) throw new RedisException("Invalid comment rate-limit result.");
            var outcome = (int)(long)result[0];
            var retryAfter = MillisecondsToSeconds((long)result[1]);
            return outcome switch
            {
                0 => new(CommentRateLimitOutcome.Accepted, Reservation: new CommentRateLimitReservation(
                    keys.UserKey.ToString(), keys.PendingKey.ToString(), keys.DuplicateKey.ToString(), reservationId,
                    request.ShortTermWindowSeconds, request.DuplicateWindowSeconds)),
                1 => new(CommentRateLimitOutcome.RateLimited, retryAfter),
                2 => new(CommentRateLimitOutcome.Duplicate, retryAfter),
                _ => throw new RedisException("Unknown comment rate-limit outcome.")
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Redis comment rate-limit reservation failed for user {UserId}.", request.UserId);
            return new(CommentRateLimitOutcome.Unavailable);
        }
    }

    public async Task<bool> RenewAsync(CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (long)await _connection.GetDatabase().ScriptEvaluateAsync(
                RenewScript, [reservation.PendingKey], [reservation.ReservationId, ToMilliseconds(LeaseSeconds)]) == 1;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Redis comment lease renewal failed for reservation {ReservationId}.", reservation.ReservationId);
            return false;
        }
    }

    public async Task CompleteAsync(CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = (long)await _connection.GetDatabase().ScriptEvaluateAsync(
                CompleteScript, [reservation.UserKey, reservation.PendingKey, reservation.DuplicateKey],
                [reservation.ReservationId, ToMilliseconds(reservation.WindowSeconds), ToMilliseconds(reservation.DuplicateWindowSeconds)]);
            if (result != 1) throw new RedisException("The comment reservation lease was lost before completion.");
        }
        catch (Exception exception)
        {
            // The database may already have committed. Never release this as a failed comment.
            _logger.LogCritical(exception, "Could not record a persisted comment for reservation {ReservationId}.", reservation.ReservationId);
            throw;
        }
    }

    public async Task ReleaseAsync(CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _connection.GetDatabase().ScriptEvaluateAsync(
                ReleaseScript, [reservation.PendingKey], [reservation.ReservationId]);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Redis comment reservation release failed for {ReservationId}; the lease will expire.", reservation.ReservationId);
        }
    }

    private static (RedisKey UserKey, RedisKey PendingKey, RedisKey DuplicateKey, RedisKey BlockKey) CreateKeys(CommentRateLimitRequest request)
    {
        var userNamespace = $"{KeyPrefix}:{{{request.UserId:N}}}";
        return ($"{userNamespace}:success", $"{userNamespace}:pending",
            $"{userNamespace}:duplicate:{request.TargetType}:{request.TargetId:N}:{request.ContentHash}", $"{userNamespace}:blocked");
    }

    private static long ToMilliseconds(int seconds) => checked((long)seconds * 1000L);
    private static int MillisecondsToSeconds(long milliseconds) => Math.Max(1, (int)Math.Ceiling(milliseconds / 1000d));
}
