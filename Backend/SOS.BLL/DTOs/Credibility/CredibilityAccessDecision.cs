using SOS.BLL.Policies.Credibility;

namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityAccessDecision(
    string FeatureCode,
    bool IsAllowed,
    string AccessMode,
    int CurrentScore,
    int RequiredScore,
    CredibilityLevel CurrentLevel,
    string Message);
