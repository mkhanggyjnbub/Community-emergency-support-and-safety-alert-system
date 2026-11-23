namespace SOS.BLL.Policies.Credibility;

public static class CredibilityAccessErrorCodes
{
    public const string FeatureRestricted = "CREDIBILITY_FEATURE_RESTRICTED";
    public const string ReadOnly = "CREDIBILITY_READ_ONLY";
    public const string ReviewRequired = "CREDIBILITY_REVIEW_REQUIRED";
    public const string RateLimited = "CREDIBILITY_RATE_LIMITED";
    public const string AccountSuspended = "ACCOUNT_SUSPENDED";

    public static string FromAccessMode(string accessMode) => accessMode switch
    {
        CredibilityAccessModes.RequireReview => ReviewRequired,
        CredibilityAccessModes.RateLimit => RateLimited,
        CredibilityAccessModes.LimitReview => RateLimited,
        _ => FeatureRestricted
    };
}
