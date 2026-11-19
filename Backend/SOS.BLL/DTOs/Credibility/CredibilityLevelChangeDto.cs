using SOS.BLL.Policies.Credibility;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityLevelChangeDto(
    int PreviousScore,
    int NewScore,
    CredibilityLevel PreviousLevel,
    CredibilityLevel NewLevel);
