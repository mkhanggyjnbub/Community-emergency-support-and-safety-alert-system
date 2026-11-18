using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Exceptions;

namespace SOS.BLL.Policies.Credibility;

public sealed class CredibilityAccessPolicy
{
    private static readonly HashSet<string> RestrictedDeniedFeatures =
    [
        CredibilityFeatureCodes.CommentCreate,
        CredibilityFeatureCodes.CheckpointWrite,
        CredibilityFeatureCodes.DangerousRouteWrite,
        CredibilityFeatureCodes.DangerZoneWrite,
        CredibilityFeatureCodes.SupporterRegister,
        CredibilityFeatureCodes.SupporterAvailability,
        CredibilityFeatureCodes.SupporterAcceptRescue
    ];

    public CredibilityAccessDecision Evaluate(
        string featureCode,
        int currentScore,
        bool isAccountSuspended = false,
        bool isAccountActive = true)
    {
        var normalizedCode = CredibilityFeatureCodes.Normalize(featureCode);
        var level = CredibilityLevels.GetLevel(currentScore);
        var decision = EvaluateByLevel(normalizedCode, currentScore, level);

        if (isAccountSuspended)
        {
            return decision with
            {
                IsAllowed = false,
                AccessMode = CredibilityAccessModes.Deny,
                Message = "This account is suspended and cannot use this feature."
            };
        }

        if (!isAccountActive)
        {
            return decision with
            {
                IsAllowed = false,
                AccessMode = CredibilityAccessModes.Deny,
                Message = "This account is not active and cannot use this feature."
            };
        }

        return decision;
    }

    public CredibilityAccessDecision EnsureAllowed(
        string featureCode,
        int currentScore,
        bool isAccountSuspended = false,
        bool isAccountActive = true)
    {
        var decision = Evaluate(featureCode, currentScore, isAccountSuspended, isAccountActive);
        if (!decision.IsAllowed)
        {
            var code = isAccountSuspended
                ? CredibilityAccessErrorCodes.AccountSuspended
                : CredibilityAccessErrorCodes.FromAccessMode(decision.AccessMode);
            throw new CredibilityAccessException(code, decision);
        }

        return decision;
    }

    private static CredibilityAccessDecision EvaluateByLevel(
        string featureCode,
        int currentScore,
        CredibilityLevel level)
    {
        if (level is CredibilityLevel.Excellent or CredibilityLevel.Good or CredibilityLevel.Warning)
        {
            return Decision(featureCode, true, CredibilityAccessModes.Allow, currentScore, 0, level,
                "This feature is available.");
        }

        if (RestrictedDeniedFeatures.Contains(featureCode))
        {
            return Decision(featureCode, false, CredibilityAccessModes.Deny, currentScore,
                CredibilityLevels.WarningMinimumScore, level,
                $"This feature requires a credibility score of at least {CredibilityLevels.WarningMinimumScore}.");
        }

        if (featureCode == CredibilityFeatureCodes.ReportCreate)
        {
            var mode = level == CredibilityLevel.Critical
                ? CredibilityAccessModes.RequireReview
                : CredibilityAccessModes.RateLimit;
            var message = level == CredibilityLevel.Critical
                ? "Reports from this credibility level require review."
                : "This feature is available with a reduced submission rate.";
            return Decision(featureCode, true, mode, currentScore,
                CredibilityLevels.WarningMinimumScore, level, message);
        }

        if (featureCode == CredibilityFeatureCodes.PublicEvidenceCreate)
        {
            return Decision(featureCode, true, CredibilityAccessModes.RequireReview, currentScore,
                CredibilityLevels.WarningMinimumScore, level,
                "Public evidence submitted at this credibility level requires review.");
        }

        if (featureCode == CredibilityFeatureCodes.PublicEvidenceUpdate)
        {
            if (level == CredibilityLevel.Critical)
            {
                return Decision(featureCode, false, CredibilityAccessModes.ReadOnly, currentScore,
                    CredibilityLevels.RestrictedMinimumScore, level,
                    $"Public evidence is read-only until the credibility score reaches {CredibilityLevels.RestrictedMinimumScore}.");
            }

            return Decision(featureCode, true, CredibilityAccessModes.RequireReview, currentScore,
                CredibilityLevels.WarningMinimumScore, level,
                "Public evidence updates at this credibility level require review.");
        }

        if (featureCode == CredibilityFeatureCodes.SafetyCircleManage && level == CredibilityLevel.Critical)
        {
            return Decision(featureCode, false, CredibilityAccessModes.ReadOnly, currentScore,
                CredibilityLevels.RestrictedMinimumScore, level,
                $"Safety Circle settings are read-only until the credibility score reaches {CredibilityLevels.RestrictedMinimumScore}.");
        }

        return Decision(featureCode, true, CredibilityAccessModes.Allow, currentScore, 0, level,
            "This safety, recovery, or read-only feature remains available.");
    }

    private static CredibilityAccessDecision Decision(
        string featureCode,
        bool isAllowed,
        string accessMode,
        int currentScore,
        int requiredScore,
        CredibilityLevel level,
        string message) =>
        new(featureCode, isAllowed, accessMode, currentScore, requiredScore, level, message);
}
