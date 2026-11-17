namespace SOS.DAL.ExternalServices.Interfaces;

public interface ICommentRateLimitStore
{
    Task<CommentRateLimitResult> TryReserveAsync(
        CommentRateLimitRequest request,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default);

    Task<bool> RenewAsync(CommentRateLimitReservation reservation, CancellationToken cancellationToken = default);

    Task CompleteAsync(CommentRateLimitReservation reservation, CancellationToken cancellationToken = default);
}

public sealed record CommentRateLimitRequest(
    Guid UserId,
    string TargetType,
    Guid TargetId,
    string ContentHash,
    int CooldownSeconds,
    int ShortTermLimit,
    int ShortTermWindowSeconds,
    int DuplicateWindowSeconds,
    int MaxRetryAfterSeconds);

public sealed record CommentRateLimitReservation(
    string UserKey,
    string PendingKey,
    string DuplicateKey,
    string ReservationId,
    int WindowSeconds = 60,
    int DuplicateWindowSeconds = 600);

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
