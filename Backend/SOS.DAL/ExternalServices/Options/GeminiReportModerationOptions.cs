namespace SOS.DAL.ExternalServices.Options;

public sealed class GeminiReportModerationOptions
{
    public const string SectionName = "GeminiReportModeration";

    public string ApiKey { get; init; } = string.Empty;
    public string Model { get; init; } = "gemini-3.5-flash-lite";
    public int RequestTimeoutSeconds { get; init; } = 10;
}
