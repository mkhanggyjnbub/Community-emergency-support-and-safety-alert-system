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
                GetAvailableMessage(featureCode));
        }

        if (RestrictedDeniedFeatures.Contains(featureCode))
        {
            return Decision(featureCode, false, CredibilityAccessModes.Deny, currentScore,
                CredibilityLevels.WarningMinimumScore, level,
                GetMinimumScoreMessage(featureCode, CredibilityLevels.WarningMinimumScore));
        }

        if (featureCode == CredibilityFeatureCodes.ReportCreate)
        {
            var mode = level == CredibilityLevel.Critical
                ? CredibilityAccessModes.RequireReview
                : CredibilityAccessModes.RateLimit;
            var message = level == CredibilityLevel.Critical
                ? $"Reports are accepted but require moderator review. The standard limit is " +
                  $"{CredibilityReportLimits.StandardLimitPerMinute} reports per minute; serious SOS or critical-safety reports are always accepted."
                : $"Reporting is limited to {CredibilityReportLimits.RestrictedLimitPerHour} reports per rolling hour. " +
                  "Serious SOS or critical-safety reports are always accepted.";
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
                $"Adding or removing Safety Circle members, reviewing join requests, renaming members, " +
                $"and enabling location sharing are unavailable until the credibility score reaches " +
                $"{CredibilityLevels.RestrictedMinimumScore}. Viewing members and disabling location sharing remain available.");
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

    private static string GetAvailableMessage(string featureCode) => featureCode switch
    {
        CredibilityFeatureCodes.CommentCreate => "Creating comments is available.",
        CredibilityFeatureCodes.CheckpointWrite =>
            "Creating, updating, and deleting checkpoint contributions are available.",
        CredibilityFeatureCodes.DangerousRouteWrite =>
            "Creating, updating, and deleting dangerous-route contributions are available.",
        CredibilityFeatureCodes.SupporterRegister => "Submitting a Supporter registration is available.",
        CredibilityFeatureCodes.SupporterAvailability => "Turning on Ready status is available.",
        CredibilityFeatureCodes.SupporterAcceptRescue => "Accepting new rescue missions is available.",
        CredibilityFeatureCodes.ReportCreate =>
            $"Submitting reports is available with the standard limit of " +
            $"{CredibilityReportLimits.StandardLimitPerMinute} reports per minute.",
        CredibilityFeatureCodes.PublicEvidenceCreate =>
            "Submitting public evidence is available without credibility review.",
        CredibilityFeatureCodes.PublicEvidenceUpdate =>
            "Updating public evidence is available without credibility review.",
        CredibilityFeatureCodes.SafetyCircleManage =>
            "Managing Safety Circle members, join requests, names, and location-sharing settings is available.",
        _ => "This feature is available."
    };

    private static string GetMinimumScoreMessage(string featureCode, int requiredScore) => featureCode switch
    {
        CredibilityFeatureCodes.CommentCreate =>
            $"Creating comments requires a credibility score of at least {requiredScore}.",
        CredibilityFeatureCodes.CheckpointWrite =>
            $"Creating, updating, or deleting checkpoint contributions requires a credibility score of at least {requiredScore}.",
        CredibilityFeatureCodes.DangerousRouteWrite =>
            $"Creating, updating, or deleting dangerous-route contributions requires a credibility score of at least {requiredScore}.",
        CredibilityFeatureCodes.SupporterRegister =>
            $"Registering as a Supporter requires a credibility score of at least {requiredScore}.",
        CredibilityFeatureCodes.SupporterAvailability =>
            $"Turning on Ready status requires a credibility score of at least {requiredScore}.",
        CredibilityFeatureCodes.SupporterAcceptRescue =>
            $"Accepting a new rescue mission requires a credibility score of at least {requiredScore}.",
        _ => $"This feature requires a credibility score of at least {requiredScore}."
    };
}
