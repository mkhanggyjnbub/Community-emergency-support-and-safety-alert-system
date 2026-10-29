namespace SOS.BLL.DTOs.Penalties;

public sealed record PenaltyDto(
    Guid PenaltyId,
    Guid BehaviorId,
    string BehaviorCode,
    string BehaviorName,
    string PenaltyName,
    int CredibilityDeduction,
    int SuspensionMinutes,
    bool IsActive,
    Guid CreatedByStaffId,
    DateTime UpdatedAt);
