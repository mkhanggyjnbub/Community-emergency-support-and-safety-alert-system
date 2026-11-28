namespace SOS.BLL.Options;

public sealed class CommentRateLimitOptions
{
    public const string SectionName = "CommentRateLimit";

    public int CooldownSeconds { get; init; } = 3;
    public int ShortTermLimit { get; init; } = 5;
    public int ShortTermWindowSeconds { get; init; } = 60;
    public int MaxRetryAfterSeconds { get; init; } = 30;
    public int DuplicateWindowSeconds { get; init; } = 600;
}
