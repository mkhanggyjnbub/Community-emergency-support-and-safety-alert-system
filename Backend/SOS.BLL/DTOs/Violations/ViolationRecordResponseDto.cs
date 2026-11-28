namespace SOS.BLL.DTOs.Violations;

public sealed record ViolationRecordResponseDto(
    Guid ViolationRecordId,
    Guid UserId,
    Guid BehaviorId,
    Guid PenaltyId,
    int AppliedCredibilityDeduction,
    int AppliedSupportPointDeduction,
    int CredibilityBalance,
    int AppliedSuspensionMinutes,
    bool IsPermanentSuspension,
    DateTime? SuspendedUntil,
    string Status,
    string Reason,
    DateTime CreatedAt,
    DateTime? AppealDeadline = null,
    DateTime? SuspendedFrom = null,
    DateTime? SupporterSuspendedUntil = null);
