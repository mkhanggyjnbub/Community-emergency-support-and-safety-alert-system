namespace SOS.DAL.Repositories.Models;
public sealed record ReportPenaltyData(Guid? ViolationRecordId, int DeductedPoints, int? BalanceAfter,
    bool AlreadyApplied, string? SkippedReason = null, int SupportDeductedPoints = 0, int? SupportBalanceAfter = null,
    int SuspensionMinutes = 0, bool PermanentSuspension = false, DateTime? SuspendedUntil = null,
    ReportBanEmailData? BanEmail = null, SOS.DAL.Entities.Notification? Notice = null, DateTime? SuspendedFrom = null, DateTime? AppealDeadline = null, string? AppealStatus = null);
public sealed record ReportPenaltyContext(bool CanDeductCredibility, Guid? BehaviorId, ReportPenaltyData? Penalty = null);

public sealed record ReportBanEmailData(string Email, string Behavior, string ReviewNote, Guid ReportId, DateTime SuspendedAt, DateTime? SuspendedUntil, bool Permanent, bool Scheduled = false);
