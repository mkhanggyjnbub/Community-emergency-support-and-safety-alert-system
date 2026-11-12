namespace SOS.BLL.DTOs.Violations;

public sealed record ViolationRecordResponseDto(
    Guid ViolationRecordId,
    Guid UserId,
    Guid BehaviorId,
    Guid PenaltyId,
    int AppliedCredibilityDeduction,
    int CredibilityBalance,
    int AppliedSuspensionMinutes,
    bool IsPermanentSuspension,
    DateTime? SuspendedUntil,
    string Status,
    string Reason,
    DateTime CreatedAt);
