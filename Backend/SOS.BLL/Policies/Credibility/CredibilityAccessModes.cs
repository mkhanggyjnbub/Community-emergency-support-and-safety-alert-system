namespace SOS.BLL.Policies.Credibility;

public static class CredibilityAccessModes
{
    public const string Allow = "ALLOW";
    public const string Deny = "BLOCK";
    public const string Block = Deny;
    public const string RateLimit = "LIMIT";
    public const string Limit = RateLimit;
    public const string RequireReview = "REVIEW";
    public const string LimitReview = "LIMIT_REVIEW";
    public const string ReadOnly = Block;

    public static IReadOnlySet<string> All { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        Allow, Limit, RequireReview, LimitReview, Block
    };
}
