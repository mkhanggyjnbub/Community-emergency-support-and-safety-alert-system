namespace SOS.Shared.Contracts.Map;

public sealed class MapPlaceDetailResponse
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
