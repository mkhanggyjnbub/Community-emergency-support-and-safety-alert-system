namespace SOS.BLL.Options;

public sealed class MapSubmissionLimitOptions
{
    public const string SectionName = "MapSubmissionLimits";

    public int MaxSubmissionsPerTypePerWindow { get; init; } = 10;
    public int WindowHours { get; init; } = 24;
    public int CooldownMinutes { get; init; } = 2;
    public int MaxPendingPublicSubmissions { get; init; } = 3;
}
