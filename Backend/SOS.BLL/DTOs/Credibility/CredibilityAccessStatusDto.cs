namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityFeatureAccessDto(
    string FeatureCode,
    string AccessMode,
    bool IsAllowed,
    int RequiredScore,
    string Message);

public sealed record CredibilityAccessStatusDto(
    int Score,
    string Level,
    int RequiredScoreForFullAccess,
    IReadOnlyList<CredibilityFeatureAccessDto> Features);
