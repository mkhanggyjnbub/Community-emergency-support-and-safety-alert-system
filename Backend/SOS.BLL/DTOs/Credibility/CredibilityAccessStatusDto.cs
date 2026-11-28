namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityFeatureAccessDto(
    string FeatureCode,
    string AccessMode,
    bool IsAllowed,
    int RequiredScore,
    string Message,
    int? MaxUsage = null,
    int? WindowMinutes = null,
    int? RemainingUsage = null,
    DateTime? ResetAt = null,
    bool RequiresReview = false);

public sealed record CredibilityAccessStatusDto(
    int Score,
    string Level,
    int RequiredScoreForFullAccess,
    IReadOnlyList<CredibilityFeatureAccessDto> Features);
