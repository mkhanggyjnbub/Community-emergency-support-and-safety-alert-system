using System.Globalization;
using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;
using StackExchange.Redis;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisCommentRateLimitStore : ICommentRateLimitStore
{
    private const string KeyPrefix = "sos:comment";

    private const string ReserveScript = """
        local serverTime = redis.call('TIME')
        local now = tonumber(serverTime[1]) * 1000 + math.floor(tonumber(serverTime[2]) / 1000)
        local reservation = ARGV[1]
        local cooldown = tonumber(ARGV[2])
        local shortWindow = tonumber(ARGV[3])
        local shortLimit = tonumber(ARGV[4])
        local dailyWindow = tonumber(ARGV[5])
        local dailyLimit = tonumber(ARGV[6])
        local locationWindow = tonumber(ARGV[7])
        local locationLimit = tonumber(ARGV[8])
        local duplicateWindow = tonumber(ARGV[9])

        redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', now - dailyWindow)
        redis.call('ZREMRANGEBYSCORE', KEYS[2], '-inf', now - locationWindow)

        if redis.call('EXISTS', KEYS[3]) == 1 then
            return {2, math.max(1, redis.call('PTTL', KEYS[3]))}
        end

        local retryAfter = 0
        local latest = redis.call('ZREVRANGE', KEYS[1], 0, 0, 'WITHSCORES')
        if #latest > 0 then
            retryAfter = math.max(retryAfter, tonumber(latest[2]) + cooldown - now)
        end

        local shortCount = redis.call('ZCOUNT', KEYS[1], now - shortWindow, '+inf')
        if shortCount >= shortLimit then
            local oldest = redis.call('ZRANGEBYSCORE', KEYS[1], now - shortWindow, '+inf', 'WITHSCORES', 'LIMIT', 0, 1)
            if #oldest > 0 then
                retryAfter = math.max(retryAfter, tonumber(oldest[2]) + shortWindow - now)
            end
        end

        local dailyCount = redis.call('ZCARD', KEYS[1])
        if dailyCount >= dailyLimit then
            local oldest = redis.call('ZRANGE', KEYS[1], 0, 0, 'WITHSCORES')
            if #oldest > 0 then
                retryAfter = math.max(retryAfter, tonumber(oldest[2]) + dailyWindow - now)
            end
        end

        local locationCount = redis.call('ZCARD', KEYS[2])
        if locationCount >= locationLimit then
            local oldest = redis.call('ZRANGE', KEYS[2], 0, 0, 'WITHSCORES')
            if #oldest > 0 then
                retryAfter = math.max(retryAfter, tonumber(oldest[2]) + locationWindow - now)
            end
        end

        if retryAfter > 0 then
            return {1, retryAfter}
        end

        redis.call('ZADD', KEYS[1], now, reservation)
        redis.call('ZADD', KEYS[2], now, reservation)
        redis.call('PEXPIRE', KEYS[1], dailyWindow + 60000)
        redis.call('PEXPIRE', KEYS[2], locationWindow + 60000)
        redis.call('SET', KEYS[3], reservation, 'PX', duplicateWindow)
        return {0, 0}
        """;

    private const string ReleaseScript = """
        redis.call('ZREM', KEYS[1], ARGV[1])
        redis.call('ZREM', KEYS[2], ARGV[1])
        if redis.call('GET', KEYS[3]) == ARGV[1] then
            redis.call('DEL', KEYS[3])
        end
        return 1
        """;

    private readonly IConnectionMultiplexer _connection;
    private readonly ILogger<RedisCommentRateLimitStore> _logger;

    public RedisCommentRateLimitStore(
        IConnectionMultiplexer connection,
        ILogger<RedisCommentRateLimitStore> logger)
    {
        _connection = connection;
        _logger = logger;
    }

    public async Task<CommentRateLimitResult> TryReserveAsync(
        CommentRateLimitRequest request,
        CancellationToken cancellationToken = default)
    {
        var reservationId = Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture);
        var keys = CreateKeys(request);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = (RedisResult[]?)await _connection.GetDatabase().ScriptEvaluateAsync(
                ReserveScript,
                [keys.UserKey, keys.LocationKey, keys.DuplicateKey],
                [
                    reservationId,
                    ToMilliseconds(request.CooldownSeconds),
                    ToMilliseconds(request.ShortTermWindowSeconds),
                    request.ShortTermLimit,
                    ToMilliseconds(request.DailyWindowSeconds),
                    request.DailyLimit,
                    ToMilliseconds(request.LocationWindowSeconds),
                    request.LocationLimit,
                    ToMilliseconds(request.DuplicateWindowSeconds)
                ]);
            cancellationToken.ThrowIfCancellationRequested();
            if (result is not { Length: >= 2 })
                throw new RedisException("Redis returned an invalid comment rate-limit result.");

            var outcome = (int)(long)result[0];
            var retryAfter = MillisecondsToSeconds((long)result[1]);
            return outcome switch
            {
                0 => new CommentRateLimitResult(
                    CommentRateLimitOutcome.Accepted,
                    Reservation: new CommentRateLimitReservation(
                        keys.UserKey.ToString(),
                        keys.LocationKey.ToString(),
                        keys.DuplicateKey.ToString(),
                        reservationId)),
                1 => new CommentRateLimitResult(CommentRateLimitOutcome.RateLimited, retryAfter),
                2 => new CommentRateLimitResult(CommentRateLimitOutcome.Duplicate, retryAfter),
                _ => throw new RedisException("Redis returned an unknown comment rate-limit outcome.")
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Redis comment rate-limit reservation failed for user {UserId} and {TargetType} {TargetId}.",
                request.UserId,
                request.TargetType,
                request.TargetId);
            return new CommentRateLimitResult(CommentRateLimitOutcome.Unavailable);
        }
    }

    public async Task ReleaseAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _connection.GetDatabase().ScriptEvaluateAsync(
                ReleaseScript,
                [reservation.UserKey, reservation.LocationKey, reservation.DuplicateKey],
                [reservation.ReservationId]);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Redis comment rate-limit rollback failed for reservation {ReservationId}.",
                reservation.ReservationId);
        }
    }

    private static (RedisKey UserKey, RedisKey LocationKey, RedisKey DuplicateKey) CreateKeys(
        CommentRateLimitRequest request)
    {
        var userId = request.UserId.ToString("N", CultureInfo.InvariantCulture);
        var targetId = request.TargetId.ToString("N", CultureInfo.InvariantCulture);
        var userNamespace = $"{KeyPrefix}:{{{userId}}}";
        return (
            $"{userNamespace}:rate:user",
            $"{userNamespace}:rate:location:{request.TargetType}:{targetId}",
            $"{userNamespace}:duplicate:{request.TargetType}:{targetId}:{request.ContentHash}");
    }

    private static long ToMilliseconds(int seconds) => checked((long)seconds * 1000L);

    private static int MillisecondsToSeconds(long milliseconds) =>
        Math.Max(1, (int)Math.Ceiling(milliseconds / 1000d));
}
