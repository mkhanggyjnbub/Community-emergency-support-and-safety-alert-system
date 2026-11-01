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
}
