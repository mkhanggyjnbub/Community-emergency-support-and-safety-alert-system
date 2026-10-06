using SOS.Shared.Contracts.Map;

namespace SOS.BLL.Services.Interfaces;

public interface IMapService
{
    MapProviderConfigurationResponse GetProviderConfiguration();

    Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchPlacesAsync(
        string? query,
        CancellationToken cancellationToken = default);

    Task<MapPlaceDetailResponse?> GetPlaceDetailAsync(
        string? refId,
        CancellationToken cancellationToken = default);
}
