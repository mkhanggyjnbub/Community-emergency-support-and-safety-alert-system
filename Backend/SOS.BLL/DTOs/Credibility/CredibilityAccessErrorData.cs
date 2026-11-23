namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityAccessErrorData(
    string FeatureCode,
    int CurrentScore,
    int RequiredScore,
    string CurrentLevel,
    string AccessMode,
    int? RemainingUsage,
    int? MaxUsage,
    DateTime? ResetAt,
    bool RequiresReview)
{
    public static CredibilityAccessErrorData FromDecision(CredibilityAccessDecision decision) =>
        new(
            decision.FeatureCode,
            decision.CurrentScore,
            decision.RequiredScore,
            decision.CurrentLevel.ToString(),
            decision.AccessMode,
            decision.RemainingUsage,
            decision.MaxUsage,
            decision.ResetAt,
            decision.RequiresReview);
}
