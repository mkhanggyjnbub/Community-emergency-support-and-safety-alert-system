namespace SOS.Shared.Constants;

public static class SupportPointEventTypes
{
    public const string InitialSupporterPoints = "initial_supporter_points";
    public const string RescueReward = "rescue_reward";
    public const string ViolationPenalty = "violation_penalty";
    public const string Restoration = "restoration";
    public const string ManualAdjustment = "manual_adjustment";
    public const string ReinstatementAdjustment = "reinstatement_adjustment";

    // Retained by the database's uniqueness rule for historical rescue bonuses.
    public const string LegacyPerformanceBonus = "performance_bonus";
}
