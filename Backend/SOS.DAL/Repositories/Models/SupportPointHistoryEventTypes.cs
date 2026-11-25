namespace SOS.DAL.Repositories.Models;

public static class SupportPointHistoryEventTypes
{
    public const string AccountInitialization = "account_initialization";
    public const string ManualAdjustment = "manual_adjustment";
    public const string RescueReward = "rescue_reward";
    public const string ViolationPenalty = "violation_penalty";
    public const string Restoration = "restoration";
    public const string ReinstatementAdjustment = "reinstatement_adjustment";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        AccountInitialization,
        ManualAdjustment,
        RescueReward,
        ViolationPenalty,
        Restoration,
        ReinstatementAdjustment
    };
}
