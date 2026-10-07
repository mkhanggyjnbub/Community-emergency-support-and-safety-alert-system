using SOS.BLL.Services.Interfaces;
using SOS.BLL.Mappings;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.BLL.DTOs.Map;
using SOS.DAL.ExternalServices.Models;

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

    public MapProviderConfigurationResponse GetProviderConfiguration()
    {
        var configuration = _providerConfiguration.GetConfiguration();
        return configuration.ToResponse();
    }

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
        var results = await _mapPlacesClient.SearchAsync(normalizedQuery, cancellationToken);
        return results.Select(place => place.ToResponse()).ToArray();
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
        var result = await _mapPlacesClient.GetDetailAsync(normalizedRefId, cancellationToken);
        return result?.ToResponse();
    }
}
