using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;

namespace SOS.BLL.Mappings;

internal static class MapMappings
{
    public static MapProviderConfigurationResponse ToResponse(
        this MapProviderConfigurationData configuration) => new()
    {
        Provider = configuration.Provider,
        ApiKey = configuration.ApiKey,
        SdkVersion = configuration.SdkVersion,
        StyleUrl = configuration.StyleUrl
    };

    public static MapPlaceSuggestionResponse ToResponse(
        this MapPlaceSuggestionData place) => new()
    {
        RefId = place.RefId,
        Name = place.Name,
        Address = place.Address,
        Display = place.Display
    };

    public static MapPlaceDetailResponse ToResponse(this MapPlaceDetailData place) => new()
    {
        Display = place.Display,
        Name = place.Name,
        Address = place.Address,
        Street = place.Street,
        Ward = place.Ward,
        District = place.District,
        City = place.City,
        Latitude = place.Latitude,
        Longitude = place.Longitude
    };

    public static MapDirectionsResponse ToResponse(
        this MapDirectionData route,
        string profile,
        DateTimeOffset calculatedAt) => new(
            profile,
            new MapDirectionGeometryResponse(
                "LineString",
                route.Coordinates
                    .Select(point => new[] { point.Longitude, point.Latitude })
                    .ToArray()),
            route.DistanceMeters,
            route.DurationSeconds,
            calculatedAt.AddSeconds(route.DurationSeconds),
            route.Steps
                .Select(step => new MapDirectionStepResponse(
                    step.Instruction,
                    step.ManeuverType,
                    step.ManeuverModifier,
                    step.RoadName,
                    step.Position.Latitude,
                    step.Position.Longitude,
                    step.DistanceMeters,
                    step.DurationSeconds))
                .ToArray());
}
