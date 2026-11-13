namespace SOS.BLL.DTOs.Penalties;

public sealed record PenaltyDto(
    Guid PenaltyId,
    Guid BehaviorId,
    string BehaviorCode,
    string BehaviorName,
    string TargetActorType,
    string PenaltyName,
    int CredibilityDeduction,
    int SupportPointDeduction,
    int SuspensionMinutes,
    bool IsPermanentSuspension,
    bool IsActive,
    Guid CreatedByStaffId,
    DateTime UpdatedAt);
