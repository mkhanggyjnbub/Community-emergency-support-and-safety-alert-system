namespace SOS.DAL.ExternalServices.Interfaces;

public interface ICommentRateLimitStore
{
    Task<CommentRateLimitResult> TryReserveAsync(
        CommentRateLimitRequest request,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default);
}

public sealed record CommentRateLimitRequest(
    Guid UserId,
    string TargetType,
    Guid TargetId,
    string ContentHash,
    int CooldownSeconds,
    int ShortTermLimit,
    int ShortTermWindowSeconds,
    int DailyLimit,
    int DailyWindowSeconds,
    int LocationLimit,
    int LocationWindowSeconds,
    int DuplicateWindowSeconds);

public sealed record CommentRateLimitReservation(
    string UserKey,
    string LocationKey,
    string DuplicateKey,
    string ReservationId);

public enum CommentRateLimitOutcome
{
    Accepted,
    RateLimited,
    Duplicate,
    Unavailable
}

public sealed record CommentRateLimitResult(
    CommentRateLimitOutcome Outcome,
    int RetryAfterSeconds = 0,
    CommentRateLimitReservation? Reservation = null);
