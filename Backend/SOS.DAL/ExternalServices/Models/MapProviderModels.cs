namespace SOS.DAL.ExternalServices.Models;

public sealed class MapPlaceSuggestionData
{
    public required string RefId { get; init; }
    public required string Name { get; init; }
    public required string Address { get; init; }
    public required string Display { get; init; }
}

public sealed class MapPlaceDetailData
{
    public required string Display { get; init; }
    public required string Name { get; init; }
    public required string Address { get; init; }
    public required string Street { get; init; }
    public required string Ward { get; init; }
    public required string District { get; init; }
    public required string City { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
}

public sealed class MapProviderConfigurationData
{
    public required string Provider { get; init; }
    public required string ApiKey { get; init; }
    public required string SdkVersion { get; init; }
    public required string StyleUrl { get; init; }
}
