using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class FallbackCommentRateLimitStore(
    RedisCommentRateLimitStore redis,
    InMemoryCommentRateLimitStore memory,
    TimeProvider clock,
    ILogger<FallbackCommentRateLimitStore> logger) : ICommentRateLimitStore
{
    // Keep an affected user on one store until the duplicate window has passed.
    private readonly Dictionary<Guid, DateTimeOffset> _fallbackUsers = [];
    private readonly object _gate = new();

    public async Task<CommentRateLimitResult> TryReserveAsync(CommentRateLimitRequest request,
        CancellationToken cancellationToken = default)
    {
        if (IsFallbackUser(request.UserId))
            return await ReserveFallbackAsync(request, cancellationToken);

        var result = await redis.TryReserveAsync(request, cancellationToken);
        if (result.Outcome != CommentRateLimitOutcome.Unavailable) return result;

        logger.LogWarning("Redis comment rate limiter unavailable; using process-local fallback.");
        return await ReserveFallbackAsync(request, cancellationToken);
    }

    public Task<CommentRateLimitRenewalResult> RenewAsync(CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default) =>
        IsMemory(reservation) ? memory.RenewAsync(reservation, cancellationToken) :
            redis.RenewAsync(reservation, cancellationToken);

    public Task<CommentRateLimitCompletionResult> CompleteAsync(CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default) =>
        IsMemory(reservation) ? memory.CompleteAsync(reservation, cancellationToken) :
            redis.CompleteAsync(reservation, cancellationToken);

    public Task ReleaseAsync(CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default) =>
        IsMemory(reservation) ? memory.ReleaseAsync(reservation, cancellationToken) :
            redis.ReleaseAsync(reservation, cancellationToken);

    public async Task<bool> RemoveDuplicateAsync(Guid userId, string targetType, Guid targetId,
        string contentHash, CancellationToken cancellationToken = default)
    {
        var local = await memory.RemoveDuplicateAsync(userId, targetType, targetId, contentHash, cancellationToken);
        if (IsFallbackUser(userId)) return local;
        return await redis.RemoveDuplicateAsync(userId, targetType, targetId, contentHash, cancellationToken);
    }

    private async Task<CommentRateLimitResult> ReserveFallbackAsync(CommentRateLimitRequest request,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var until = clock.GetUtcNow().AddSeconds(request.DuplicateWindowSeconds);
            _fallbackUsers[request.UserId] = until;
            if (_fallbackUsers.Count > 4096)
                foreach (var expired in _fallbackUsers.Where(item => item.Value <= clock.GetUtcNow())
                    .Select(item => item.Key).ToArray())
                    _fallbackUsers.Remove(expired);
        }
        return await memory.TryReserveAsync(request, cancellationToken);
    }

    private bool IsFallbackUser(Guid userId)
    {
        lock (_gate)
        {
            if (!_fallbackUsers.TryGetValue(userId, out var until)) return false;
            if (until > clock.GetUtcNow()) return true;
            _fallbackUsers.Remove(userId);
            return false;
        }
    }

    private static bool IsMemory(CommentRateLimitReservation reservation) =>
        reservation.UserKey.StartsWith("memory:comment:", StringComparison.Ordinal);
}
