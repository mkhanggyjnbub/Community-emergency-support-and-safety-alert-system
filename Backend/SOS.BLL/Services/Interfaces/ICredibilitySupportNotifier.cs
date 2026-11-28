namespace SOS.BLL.Services.Interfaces;

/// <summary>
/// Queues user-facing notifications emitted by credibility, violation, and
/// Support Point workflows. Business services call this only after their
/// state-changing transaction has completed successfully.
/// </summary>
public interface ICredibilitySupportNotifier
{
    Task NotifyCredibilityPointChangedAsync(
        Guid administratorId,
        Guid recipientUserId,
        Guid historyId,
        int pointDelta,
        int balanceAfter,
        string reason,
        CancellationToken cancellationToken = default);

    Task NotifyCredibilityLevelChangedAsync(
        Guid recipientUserId,
        int previousScore,
        int newScore,
        string previousLevel,
        string newLevel,
        CancellationToken cancellationToken = default);

    Task NotifyCredibilityRestoreRequestedAsync(
        Guid requesterUserId,
        Guid restoreRequestId,
        CancellationToken cancellationToken = default,
        string staffRole = "Administrator");

    Task NotifyCredibilityRestoreReviewedAsync(
        Guid reviewerStaffId,
        Guid requesterUserId,
        Guid restoreRequestId,
        string decision,
        int? restoredPoints,
        string reviewNote,
        CancellationToken cancellationToken = default);

    Task NotifyViolationAppliedAsync(
        Guid? handledByStaffId,
        Guid recipientUserId,
        Guid violationRecordId,
        int credibilityDeduction,
        int supportPointDeduction,
        int credibilityBalance,
        int suspensionMinutes,
        bool permanentSuspension,
        string reason,
        CancellationToken cancellationToken = default,
        DateTime? appealDeadline = null, DateTime? supporterSuspendedUntil = null);

    Task NotifySupportPointChangedAsync(
        Guid administratorId,
        Guid recipientUserId,
        Guid supportPointHistoryId,
        int pointDelta,
        int balanceAfter,
        string reason,
        CancellationToken cancellationToken = default);

    Task NotifySupportRestoreRequestedAsync(
        Guid requesterUserId,
        Guid restoreRequestId,
        CancellationToken cancellationToken = default,
        string staffRole = "Administrator");

    Task NotifySupportRestoreReviewedAsync(
        Guid reviewerStaffId,
        Guid requesterUserId,
        Guid restoreRequestId,
        string decision,
        int? restoredPoints,
        string reviewNote,
        CancellationToken cancellationToken = default);

    Task NotifySupporterLifecycleChangedAsync(
        Guid recipientUserId,
        string eventType,
        string? supporterStatus,
        int supportPoints,
        string reason,
        DateTime? cooldownUntil,
        CancellationToken cancellationToken = default);
}
