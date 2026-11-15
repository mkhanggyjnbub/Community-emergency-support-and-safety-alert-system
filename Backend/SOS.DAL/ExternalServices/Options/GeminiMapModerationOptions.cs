namespace SOS.DAL.ExternalServices.Options;

public sealed class GeminiMapModerationOptions
{
    public const string SectionName = "GeminiMapModeration";

    public bool Enabled { get; init; }
    public string ApiKey { get; init; } = string.Empty;
    public string BaseUrl { get; init; } = "https://generativelanguage.googleapis.com/v1beta/";
    public string Model { get; init; } = "gemini-3.5-flash-lite";
    public int RequestTimeoutSeconds { get; init; } = 30;
}
