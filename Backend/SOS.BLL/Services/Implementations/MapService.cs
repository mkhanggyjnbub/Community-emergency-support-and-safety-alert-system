using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.Shared.Contracts.Map;

namespace SOS.BLL.Services.Implementations;

public sealed class MapService : IMapService
{
    private readonly IMapProviderConfiguration _providerConfiguration;
    private readonly IMapPlacesClient _mapPlacesClient;

    public MapService(
        IMapProviderConfiguration providerConfiguration,
        IMapPlacesClient mapPlacesClient)
    {
        _providerConfiguration = providerConfiguration;
        _mapPlacesClient = mapPlacesClient;
    }

    public MapProviderConfigurationResponse GetProviderConfiguration() =>
        _providerConfiguration.GetConfiguration();

    public async Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchPlacesAsync(
        string? query,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = query?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedQuery) || normalizedQuery.Length < 2)
        {
            return [];
        }

        // The combined result includes temporary Mapbox data, so BLL must not cache it.
        return await _mapPlacesClient.SearchAsync(normalizedQuery, cancellationToken);
    }

    public async Task<MapPlaceDetailResponse?> GetPlaceDetailAsync(
        string? refId,
        CancellationToken cancellationToken = default)
    {
        var normalizedRefId = refId?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedRefId))
        {
            throw new ArgumentException("Place id is required.", nameof(refId));
        }

        // The result may contain temporary Mapbox data, so BLL must not cache it.
        return await _mapPlacesClient.GetDetailAsync(normalizedRefId, cancellationToken);
    }
}
