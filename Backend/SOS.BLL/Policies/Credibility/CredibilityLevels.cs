namespace SOS.BLL.Policies.Credibility;

public static class CredibilityLevels
{
    public const int MinimumScore = 0;
    public const int CriticalMinimumScore = MinimumScore;
    public const int RestrictedMinimumScore = 20;
    public const int WarningMinimumScore = 50;
    public const int GoodMinimumScore = 80;
    public const int ExcellentMinimumScore = 90;
    public const int FullAccessMinimumScore = ExcellentMinimumScore;
    public const int MaximumScore = 100;

    public static CredibilityLevel GetLevel(int score)
    {
        ValidateScore(score);

        return score switch
        {
            >= ExcellentMinimumScore => CredibilityLevel.Excellent,
            >= GoodMinimumScore => CredibilityLevel.Good,
            >= WarningMinimumScore => CredibilityLevel.Warning,
            >= RestrictedMinimumScore => CredibilityLevel.Restricted,
            _ => CredibilityLevel.Critical
        };
    }

    public static void ValidateScore(int score)
    {
        if (score is < MinimumScore or > MaximumScore)
        {
            throw new ArgumentOutOfRangeException(
                nameof(score),
                score,
                $"Credibility score must be between {MinimumScore} and {MaximumScore}.");
        }
    }
}
