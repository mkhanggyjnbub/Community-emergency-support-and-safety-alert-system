using SOS.Shared.Contracts.Map;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapPlacesProvider
{
    string Name { get; }

    bool IsEnabled { get; }

    bool CanHandleReference(string placeId);

    Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailResponse?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default);
}
