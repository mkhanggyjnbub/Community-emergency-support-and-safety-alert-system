namespace SOS.BLL.DTOs.Penalties;

public sealed record UpdatePenaltyDto(
    Guid BehaviorId,
    string PenaltyName,
    int CredibilityDeduction,
    int SuspensionMinutes,
    bool IsActive,
    bool IsPermanentSuspension = false,
    int SupportPointDeduction = 0);
