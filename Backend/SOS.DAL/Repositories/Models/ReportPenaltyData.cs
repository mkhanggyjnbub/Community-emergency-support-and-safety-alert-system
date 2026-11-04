namespace SOS.DAL.Repositories.Models;
public sealed record ReportPenaltyData(Guid? ViolationRecordId, int DeductedPoints, int? BalanceAfter,
    bool AlreadyApplied, string? SkippedReason = null);
public sealed record ReportPenaltyContext(bool CanDeductCredibility, Guid? BehaviorId, ReportPenaltyData? Penalty = null);
