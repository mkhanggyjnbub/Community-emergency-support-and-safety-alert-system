namespace SOS.DAL.ExternalServices.Nominatim;

public sealed class NominatimOptions
{
    public const string SectionName = "Nominatim";

    public bool Enabled { get; init; } = true;

    public string BaseUrl { get; init; } = "https://nominatim.openstreetmap.org/";

    public string UserAgent { get; init; } = "SOS-Community-Emergency-Map/1.0";

    public int CacheMinutes { get; init; } = 60;

    public int RequestTimeoutSeconds { get; init; } = 3;
}
