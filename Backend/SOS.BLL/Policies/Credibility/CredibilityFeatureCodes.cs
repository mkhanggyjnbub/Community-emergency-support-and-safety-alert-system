namespace SOS.BLL.Policies.Credibility;

public static class CredibilityFeatureCodes
{
    public const string CommentCreate = "COMMENT_CREATE";
    public const string CheckpointWrite = "CHECKPOINT_WRITE";
    public const string DangerousRouteWrite = "DANGEROUS_ROUTE_WRITE";
    public const string ReportCreate = "REPORT_CREATE";
    public const string PublicEvidenceCreate = "PUBLIC_EVIDENCE_CREATE";
    public const string PublicEvidenceUpdate = "PUBLIC_EVIDENCE_UPDATE";
    public const string SafetyCircleManage = "SAFETY_CIRCLE_MANAGE";
    public const string SupporterRegister = "SUPPORTER_REGISTER";
    public const string SupporterAvailability = "SUPPORTER_AVAILABILITY";
    public const string SupporterAcceptRescue = "SUPPORTER_ACCEPT_RESCUE";

    public const string SosTrigger = "SOS_TRIGGER";
    public const string SosCancel = "SOS_CANCEL";
    public const string SosShortcutManage = "SOS_SHORTCUT_MANAGE";
    public const string SosCountdownManage = "SOS_COUNTDOWN_MANAGE";
    public const string EmergencyContactManage = "EMERGENCY_CONTACT_MANAGE";
    public const string ActiveSosEvidenceCreate = "ACTIVE_SOS_EVIDENCE_CREATE";
    public const string CredibilityView = "CREDIBILITY_VIEW";
    public const string CredibilityHistoryView = "CREDIBILITY_HISTORY_VIEW";
    public const string CredibilityCheckIn = "CREDIBILITY_CHECK_IN";
    public const string CredibilityRestoreRequest = "CREDIBILITY_RESTORE_REQUEST";
    public const string ViolationBehaviorView = "VIOLATION_BEHAVIOR_VIEW";
    public const string PenaltyView = "PENALTY_VIEW";
    public const string NotificationView = "NOTIFICATION_VIEW";
    public const string MapRead = "MAP_READ";
    public const string ActiveRescueUpdate = "ACTIVE_RESCUE_UPDATE";

    public static IReadOnlyList<string> Common { get; } =
    [
        CommentCreate,
        CheckpointWrite,
        DangerousRouteWrite,
        ReportCreate,
        PublicEvidenceCreate,
        PublicEvidenceUpdate,
        SafetyCircleManage,
        SosTrigger,
        SosCancel,
        SosShortcutManage,
        SosCountdownManage,
        EmergencyContactManage,
        ActiveSosEvidenceCreate,
        CredibilityView,
        CredibilityHistoryView,
        CredibilityCheckIn,
        CredibilityRestoreRequest,
        ViolationBehaviorView,
        PenaltyView,
        NotificationView,
        MapRead
    ];

    public static IReadOnlyList<string> CustomerOnly { get; } =
    [
        SupporterRegister
    ];

    public static IReadOnlyList<string> SupporterOnly { get; } =
    [
        SupporterAvailability,
        SupporterAcceptRescue,
        ActiveRescueUpdate
    ];

    public static IReadOnlyList<string> RestrictionAwareCommon { get; } =
    [
        CommentCreate,
        CheckpointWrite,
        DangerousRouteWrite,
        ReportCreate,
        SafetyCircleManage
    ];

    public static IReadOnlyList<string> RestrictionAwareCustomerOnly { get; } =
    [
        SupporterRegister
    ];

    public static IReadOnlyList<string> RestrictionAwareSupporterOnly { get; } =
    [
        SupporterAvailability,
        SupporterAcceptRescue
    ];

    public static IReadOnlyList<string> All { get; } = Common
        .Concat(CustomerOnly)
        .Concat(SupporterOnly)
        .ToArray();

    private static readonly HashSet<string> KnownCodes = new(All, StringComparer.Ordinal);

    public static IReadOnlyList<string> GetForActorType(string? actorType) =>
        actorType?.Trim().ToUpperInvariant() switch
        {
            "CUSTOMER" => Common.Concat(CustomerOnly).ToArray(),
            "SUPPORTER" => Common.Concat(SupporterOnly).ToArray(),
            _ => []
        };

    public static IReadOnlyList<string> GetRestrictionAwareForActorType(string? actorType) =>
        actorType?.Trim().ToUpperInvariant() switch
        {
            "CUSTOMER" => RestrictionAwareCommon
                .Concat(RestrictionAwareCustomerOnly)
                .ToArray(),
            "SUPPORTER" => RestrictionAwareCommon
                .Concat(RestrictionAwareSupporterOnly)
                .ToArray(),
            _ => []
        };

    public static bool IsApplicableToActorType(string featureCode, string? actorType)
    {
        var normalized = Normalize(featureCode);
        return GetForActorType(actorType).Contains(normalized, StringComparer.Ordinal);
    }

    public static string Normalize(string featureCode)
    {
        if (string.IsNullOrWhiteSpace(featureCode))
        {
            throw new ArgumentException("Feature code is required.", nameof(featureCode));
        }

        var normalized = featureCode.Trim().ToUpperInvariant();
        if (!KnownCodes.Contains(normalized))
        {
            throw new ArgumentException($"Unknown credibility feature code '{featureCode}'.", nameof(featureCode));
        }

        return normalized;
    }
}
