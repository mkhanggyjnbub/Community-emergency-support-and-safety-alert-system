namespace SOS.DAL.ExternalServices.Interfaces;

public interface ICommentRateLimitStore
{
    Task<CommentRateLimitResult> TryReserveAsync(
        CommentRateLimitRequest request,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default);

    Task<bool> RemoveDuplicateAsync(
        Guid userId,
        string targetType,
        Guid targetId,
        string contentHash,
        CancellationToken cancellationToken = default);

    Task<CommentRateLimitRenewalResult> RenewAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default);

    Task<CommentRateLimitCompletionResult> CompleteAsync(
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
    int DuplicateWindowSeconds,
    int MaxRetryAfterSeconds,
    int DailyLimit = 60,
    int DailyWindowSeconds = 86400,
    int PerTargetLimit = 5,
    int PerTargetWindowSeconds = 600);

public sealed record CommentRateLimitReservation(
    string UserKey,
    string PendingKey,
    string DuplicateKey,
    string ReservationId,
    int WindowSeconds = 60,
    int DuplicateWindowSeconds = 600,
    string DailyKey = "",
    string TargetKey = "",
    int DailyWindowSeconds = 86400,
    int PerTargetWindowSeconds = 600);

public enum CommentRateLimitOutcome
{
    Accepted,
    RateLimited,
    Duplicate,
    Unavailable
}

public enum CommentRateLimitRenewalOutcome
{
    Renewed,
    LeaseLost,
    TemporarilyUnavailable
}

public sealed record CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome Outcome);

public enum CommentRateLimitCompletionOutcome
{
    Completed,
    AlreadyCompleted,
    TemporarilyUnavailable
}

public sealed record CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome Outcome);

public sealed record CommentRateLimitResult(
    CommentRateLimitOutcome Outcome,
    int RetryAfterSeconds = 0,
    CommentRateLimitReservation? Reservation = null);
