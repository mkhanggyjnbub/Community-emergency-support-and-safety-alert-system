namespace SOS.Shared.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyLengthBytes = 32;

    public string Key { get; init; } = string.Empty;
    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public int ExpireMinutes { get; init; } = 15;
}
