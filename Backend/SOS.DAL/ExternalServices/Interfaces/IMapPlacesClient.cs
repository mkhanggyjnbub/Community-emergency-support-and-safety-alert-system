using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapPlacesClient
{
    Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailData?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailData?> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default);
}
