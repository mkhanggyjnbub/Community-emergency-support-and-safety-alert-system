namespace SOS.DAL.ExternalServices.Mapbox;

public sealed class MapboxOptions
{
    public const string SectionName = "Mapbox";

    public string AccessToken { get; init; } = string.Empty;

    public string SdkVersion { get; init; } = "3.30.0";

    public string StyleUrl { get; init; } = "mapbox://styles/mapbox/streets-v12";

    public int RequestTimeoutSeconds { get; init; } = 5;
}
