namespace SOS.BLL.DTOs.Violations;

public sealed record PenaltyAppealDto(
    Guid ViolationRecordId, Guid? ReportId, string UserName, string Violation, string? Description,
    string Severity, int DeductedPoints, int DeductedSupportPoints, int DurationMinutes, string Scope,
    DateTime IssuedAt, DateTime AppealDeadline, bool CanAppeal, string Status,
    DateTime? SuspendedFrom, DateTime? SuspendedUntil, bool Permanent, DateTime? SupporterSuspendedUntil,
    string? AppealReason, DateTime? SubmittedAt, string? ReviewNote, DateTime? ReviewedAt, Guid? RestoreRequestId = null);

public sealed record PenaltyAppealPage(IReadOnlyList<PenaltyAppealDto> Items, int TotalItems, int Page, int PageSize);
public sealed record SubmitPenaltyAppealRequest(string Reason);
public sealed record ReviewPenaltyAppealRequest(string Decision, string ReviewNote);
