namespace SOS.BLL.DTOs.Penalties;

public sealed record CreatePenaltyDto(
    Guid BehaviorId,
    string PenaltyName,
    int CredibilityDeduction,
    int SuspensionMinutes,
    bool IsActive = true,
    bool IsPermanentSuspension = false,
    int SupportPointDeduction = 0);
