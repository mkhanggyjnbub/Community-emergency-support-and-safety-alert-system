using SOS.Shared.Contracts.Map;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapPlacesClient
{
    Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailResponse?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default);
}
