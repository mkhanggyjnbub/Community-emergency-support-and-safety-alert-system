using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Exceptions;

namespace SOS.BLL.Policies.Credibility;

public sealed class CredibilityAccessPolicy
{
    public CredibilityAccessDecision Evaluate(string featureCode, int currentScore,
        bool isAccountSuspended = false, bool isAccountActive = true)
    {
        var code = CredibilityFeatureCodes.Normalize(featureCode);
        var level = CredibilityLevels.GetLevel(currentScore);
        var decision = EvaluateFallback(code, currentScore, level);
        if (isAccountSuspended)
            return decision with { IsAllowed = false, AccessMode = CredibilityAccessModes.Block,
                Message = "This account is suspended and cannot use this feature." };
        if (!isAccountActive)
            return decision with { IsAllowed = false, AccessMode = CredibilityAccessModes.Block,
                Message = "This account is not active and cannot use this feature." };
        return decision;
    }

    public CredibilityAccessDecision EvaluateRule(string featureCode, int currentScore, string accessType,
        int? maxUsage, int? remainingUsage, DateTime? resetAt, Guid ruleId, int ruleVersion,
        bool isAccountSuspended, bool isAccountActive)
    {
        var code = CredibilityFeatureCodes.Normalize(featureCode);
        var level = CredibilityLevels.GetLevel(currentScore);
        if (CredibilityFeatureCodes.IsSafetyFloor(code))
            return Decision(code, true, CredibilityAccessModes.Allow, currentScore, level,
                "This essential safety or recovery feature remains available.");
        var mode = accessType.Trim().ToUpperInvariant();
        if (!CredibilityAccessModes.All.Contains(mode))
            return Evaluate(code, currentScore, isAccountSuspended, isAccountActive);
        var allowed = mode != CredibilityAccessModes.Block;
        var decision = Decision(code, allowed, mode, currentScore, level,
            Message(code, mode, maxUsage, remainingUsage), maxUsage, null, remainingUsage, resetAt,
            mode is CredibilityAccessModes.RequireReview or CredibilityAccessModes.LimitReview,
            ruleId, ruleVersion);
        if (isAccountSuspended)
            return decision with { IsAllowed = false, AccessMode = CredibilityAccessModes.Block,
                Message = "This account is suspended and cannot use this feature." };
        if (!isAccountActive)
            return decision with { IsAllowed = false, AccessMode = CredibilityAccessModes.Block,
                Message = "This account is not active and cannot use this feature." };
        return decision;
    }

    public CredibilityAccessDecision EnsureAllowed(string featureCode, int currentScore,
        bool isAccountSuspended = false, bool isAccountActive = true)
    {
        var decision = Evaluate(featureCode, currentScore, isAccountSuspended, isAccountActive);
        EnsureAllowed(decision, isAccountSuspended);
        return decision;
    }

    public static void EnsureAllowed(CredibilityAccessDecision decision, bool isAccountSuspended = false)
    {
        if (decision.IsAllowed) return;
        throw new CredibilityAccessException(
            isAccountSuspended ? CredibilityAccessErrorCodes.AccountSuspended
                : CredibilityAccessErrorCodes.FromAccessMode(decision.AccessMode), decision);
    }

    private static CredibilityAccessDecision EvaluateFallback(string code, int score, CredibilityLevel level)
    {
        if (CredibilityFeatureCodes.IsSafetyFloor(code) || level == CredibilityLevel.Excellent)
            return Decision(code, true, CredibilityAccessModes.Allow, score, level, "This feature is available.");

        if (level == CredibilityLevel.Good)
        {
            return code switch
            {
                CredibilityFeatureCodes.CommentCreate => Limited(code, score, level, 20, 1440, false),
                CredibilityFeatureCodes.CheckpointCreate => Limited(code, score, level, 5, 1440, true),
                CredibilityFeatureCodes.DangerousRouteCreate => Limited(code, score, level, 3, 1440, true),
                CredibilityFeatureCodes.ReportCreate => Limited(code, score, level, 10, 1440, false),
                CredibilityFeatureCodes.CheckpointUpdate or CredibilityFeatureCodes.CheckpointDelete
                    or CredibilityFeatureCodes.DangerousRouteUpdate or CredibilityFeatureCodes.DangerousRouteDelete =>
                    Review(code, score, level),
                _ => Decision(code, true, CredibilityAccessModes.Allow, score, level, "This feature is available.")
            };
        }

        if (level == CredibilityLevel.Warning)
        {
            return code switch
            {
                CredibilityFeatureCodes.CommentCreate => Limited(code, score, level, 10, 1440, false),
                CredibilityFeatureCodes.CheckpointCreate => Limited(code, score, level, 3, 1440, true),
                CredibilityFeatureCodes.DangerousRouteCreate => Limited(code, score, level, 2, 1440, true),
                CredibilityFeatureCodes.ReportCreate => Limited(code, score, level, 5, 1440, true),
                CredibilityFeatureCodes.CheckpointUpdate or CredibilityFeatureCodes.CheckpointDelete
                    or CredibilityFeatureCodes.DangerousRouteUpdate or CredibilityFeatureCodes.DangerousRouteDelete =>
                    Review(code, score, level),
                _ => Decision(code, true, CredibilityAccessModes.Allow, score, level, "This feature is available.")
            };
        }

        if (level == CredibilityLevel.Restricted)
        {
            return code switch
            {
                CredibilityFeatureCodes.CommentCreate => Limited(code, score, level, 5, 1440, false),
                CredibilityFeatureCodes.CheckpointCreate => Limited(code, score, level, 2, 1440, true),
                CredibilityFeatureCodes.DangerousRouteCreate => Limited(code, score, level, 1, 1440, true),
                CredibilityFeatureCodes.ReportCreate => Limited(code, score, level, 3, 1440, true),
                CredibilityFeatureCodes.CommentUpdate or CredibilityFeatureCodes.CheckpointUpdate
                    or CredibilityFeatureCodes.CheckpointDelete or CredibilityFeatureCodes.DangerousRouteUpdate
                    or CredibilityFeatureCodes.DangerousRouteDelete => Review(code, score, level),
                CredibilityFeatureCodes.SupporterRegister or CredibilityFeatureCodes.SupporterReady
                    or CredibilityFeatureCodes.RescueAccept => Blocked(code, score, level),
                _ => Decision(code, true, CredibilityAccessModes.Allow, score, level, "This feature is available.")
            };
        }

        return code switch
        {
            CredibilityFeatureCodes.ReportCreate => Limited(code, score, level, 2, 1440, true),
            CredibilityFeatureCodes.CommentCreate or CredibilityFeatureCodes.CommentUpdate
                or CredibilityFeatureCodes.CheckpointCreate or CredibilityFeatureCodes.CheckpointUpdate
                or CredibilityFeatureCodes.CheckpointDelete or CredibilityFeatureCodes.DangerousRouteCreate
                or CredibilityFeatureCodes.DangerousRouteUpdate or CredibilityFeatureCodes.DangerousRouteDelete
                or CredibilityFeatureCodes.SupporterRegister or CredibilityFeatureCodes.SupporterReady
                or CredibilityFeatureCodes.RescueAccept => Blocked(code, score, level),
            _ => Decision(code, true, CredibilityAccessModes.Allow, score, level, "This feature is available.")
        };
    }

    private static CredibilityAccessDecision Limited(string code, int score, CredibilityLevel level,
        int maxUsage, int windowMinutes, bool review) =>
        Decision(code, true, review ? CredibilityAccessModes.LimitReview : CredibilityAccessModes.Limit,
            score, level, $"Usage is limited to {maxUsage} time(s) per rolling {windowMinutes} minutes.",
            maxUsage, windowMinutes, null, null, review);

    private static CredibilityAccessDecision Blocked(string code, int score, CredibilityLevel level) =>
        Decision(code, false, CredibilityAccessModes.Block, score, level,
            "This feature is unavailable at the current credibility level.");

    private static CredibilityAccessDecision Review(string code, int score, CredibilityLevel level) =>
        Decision(code, true, CredibilityAccessModes.RequireReview, score, level,
            "This action will be submitted for moderator review.", requiresReview: true);

    private static string Message(string code, string mode, int? maximum, int? remaining) => mode switch
    {
        CredibilityAccessModes.Allow => "This feature is available.",
        CredibilityAccessModes.Block => "This feature is unavailable at the current credibility level.",
        CredibilityAccessModes.RequireReview => "This action will be submitted for moderator review.",
        CredibilityAccessModes.LimitReview => $"This action requires review. {remaining ?? 0} of {maximum ?? 0} usage(s) remain.",
        CredibilityAccessModes.Limit => $"{remaining ?? 0} of {maximum ?? 0} usage(s) remain.",
        _ => $"Access to {code} is controlled by credibility policy."
    };

    private static CredibilityAccessDecision Decision(string code, bool allowed, string mode, int score,
        CredibilityLevel level, string message, int? maxUsage = null, int? windowMinutes = null,
        int? remainingUsage = null,
        DateTime? resetAt = null, bool requiresReview = false, Guid? ruleId = null, int? ruleVersion = null) =>
        new(code, allowed, mode, score,
            mode == CredibilityAccessModes.Block ? MinimumAccessScore(code) : CredibilityLevels.FullAccessMinimumScore,
            level, message,
            maxUsage, windowMinutes, remainingUsage, resetAt, requiresReview, ruleId, ruleVersion);

    private static int MinimumAccessScore(string code) => code switch
    {
        CredibilityFeatureCodes.SupporterRegister or CredibilityFeatureCodes.SupporterReady
            or CredibilityFeatureCodes.RescueAccept => CredibilityLevels.WarningMinimumScore,
        CredibilityFeatureCodes.CommentCreate or CredibilityFeatureCodes.CommentUpdate
            or CredibilityFeatureCodes.CheckpointCreate or CredibilityFeatureCodes.CheckpointUpdate
            or CredibilityFeatureCodes.CheckpointDelete or CredibilityFeatureCodes.DangerousRouteCreate
            or CredibilityFeatureCodes.DangerousRouteUpdate or CredibilityFeatureCodes.DangerousRouteDelete =>
            CredibilityLevels.RestrictedMinimumScore,
        _ => CredibilityLevels.MinimumScore
    };
}
