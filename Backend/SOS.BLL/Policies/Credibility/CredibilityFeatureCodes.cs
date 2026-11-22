namespace SOS.BLL.Policies.Credibility;

public static class CredibilityFeatureCodes
{
    public const string CommentCreate = "COMMENT_CREATE";
    public const string CommentUpdate = "COMMENT_UPDATE";
    public const string CheckpointCreate = "CHECKPOINT_CREATE";
    public const string CheckpointUpdate = "CHECKPOINT_UPDATE";
    public const string CheckpointDelete = "CHECKPOINT_DELETE";
    public const string DangerousRouteCreate = "DANGEROUS_ROUTE_CREATE";
    public const string DangerousRouteUpdate = "DANGEROUS_ROUTE_UPDATE";
    public const string DangerousRouteDelete = "DANGEROUS_ROUTE_DELETE";
    public const string ReportCreate = "REPORT_CREATE";
    public const string SupporterRegister = "SUPPORTER_REGISTER";
    public const string SupporterReady = "SUPPORTER_READY";
    public const string RescueAccept = "RESCUE_ACCEPT";

    public const string CheckpointWrite = CheckpointCreate;
    public const string DangerousRouteWrite = DangerousRouteCreate;
    public const string SupporterAvailability = SupporterReady;
    public const string SupporterAcceptRescue = RescueAccept;

    public const string PublicEvidenceCreate = "PUBLIC_EVIDENCE_CREATE";
    public const string PublicEvidenceUpdate = "PUBLIC_EVIDENCE_UPDATE";
    public const string SafetyCircleManage = "SAFETY_CIRCLE_MANAGE";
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

    public static IReadOnlyList<string> RestrictionAwareCommon { get; } =
    [
        CommentCreate, CommentUpdate,
        CheckpointCreate, CheckpointUpdate, CheckpointDelete,
        DangerousRouteCreate, DangerousRouteUpdate, DangerousRouteDelete,
        ReportCreate
    ];

    public static IReadOnlyList<string> RestrictionAwareCustomerOnly { get; } = [SupporterRegister];
    public static IReadOnlyList<string> RestrictionAwareSupporterOnly { get; } = [SupporterReady, RescueAccept];

    public static IReadOnlyList<string> EmergencyAndRecovery { get; } =
    [
        SosTrigger, SosCancel, SosShortcutManage, SosCountdownManage, EmergencyContactManage,
        ActiveSosEvidenceCreate, CredibilityView, CredibilityHistoryView, CredibilityCheckIn,
        CredibilityRestoreRequest, ViolationBehaviorView, PenaltyView, NotificationView, MapRead,
        ActiveRescueUpdate, SafetyCircleManage
    ];

    public static IReadOnlyList<string> Common { get; } = RestrictionAwareCommon
        .Concat([PublicEvidenceCreate, PublicEvidenceUpdate])
        .Concat(EmergencyAndRecovery)
        .ToArray();
    public static IReadOnlyList<string> CustomerOnly { get; } = [SupporterRegister];
    public static IReadOnlyList<string> SupporterOnly { get; } = [SupporterReady, RescueAccept, ActiveRescueUpdate];
    public static IReadOnlyList<string> All { get; } = Common.Concat(CustomerOnly).Concat(SupporterOnly).Distinct().ToArray();

    private static readonly HashSet<string> KnownCodes = new(All, StringComparer.Ordinal);
    private static readonly HashSet<string> SafetyFloor = new(EmergencyAndRecovery, StringComparer.Ordinal);

    public static IReadOnlyList<string> GetForActorType(string? actorType) => actorType?.Trim().ToUpperInvariant() switch
    {
        "CUSTOMER" => Common.Concat(CustomerOnly).Distinct().ToArray(),
        "SUPPORTER" => Common.Concat(SupporterOnly).Distinct().ToArray(),
        _ => []
    };

    public static IReadOnlyList<string> GetRestrictionAwareForActorType(string? actorType) =>
        actorType?.Trim().ToUpperInvariant() switch
        {
            "CUSTOMER" => RestrictionAwareCommon.Concat(RestrictionAwareCustomerOnly).ToArray(),
            "SUPPORTER" => RestrictionAwareCommon.Concat(RestrictionAwareSupporterOnly).ToArray(),
            _ => []
        };

    public static bool IsApplicableToActorType(string featureCode, string? actorType) =>
        GetForActorType(actorType).Contains(Normalize(featureCode), StringComparer.Ordinal);

    public static bool IsSafetyFloor(string featureCode) => SafetyFloor.Contains(Normalize(featureCode));

    public static string Normalize(string featureCode)
    {
        if (string.IsNullOrWhiteSpace(featureCode)) throw new ArgumentException("Feature code is required.", nameof(featureCode));
        var normalized = featureCode.Trim().ToUpperInvariant();
        if (!KnownCodes.Contains(normalized)) throw new ArgumentException($"Unsupported credibility feature code '{normalized}'.", nameof(featureCode));
        return normalized;
    }
}
