using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapPlacesProvider
{
    string Name { get; }

    bool IsEnabled { get; }

    bool CanHandleReference(string placeId);

    Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailData?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default);
}
