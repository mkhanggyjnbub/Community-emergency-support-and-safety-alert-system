namespace SOS.BLL.Options;

public sealed class CommentRateLimitOptions
{
    public const string SectionName = "CommentRateLimit";

    public int CooldownSeconds { get; init; } = 10;
    public int ShortTermLimit { get; init; } = 15;
    public int ShortTermWindowSeconds { get; init; } = 600;
    public int DailyLimit { get; init; } = 60;
    public int DailyWindowSeconds { get; init; } = 86400;
    public int PerTargetLimit { get; init; } = 5;
    public int PerTargetWindowSeconds { get; init; } = 600;
    public int MaxRetryAfterSeconds { get; init; } = 30;
    public int DuplicateWindowSeconds { get; init; } = 600;
}
