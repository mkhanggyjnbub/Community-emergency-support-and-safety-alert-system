using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.Shared.Contracts.Map;

namespace SOS.DAL.ExternalServices.Mapbox;

public sealed class MapboxPlacesClient : IMapPlacesProvider
{
    private readonly HttpClient _httpClient;
    private readonly MapboxOptions _options;

    public MapboxPlacesClient(HttpClient httpClient, IOptions<MapboxOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public string Name => "Mapbox";

    public bool IsEnabled => true;

    public bool CanHandleReference(string placeId) =>
        !placeId.StartsWith("osm:", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var response = await GetGeocodingResponseAsync(
            query,
            10,
            true,
            cancellationToken);

        return response?.Features
            .Where(feature => !string.IsNullOrWhiteSpace(GetPlaceId(feature)))
            .Select(feature => new MapPlaceSuggestionResponse
            {
                RefId = GetPlaceId(feature),
                Name = GetName(feature),
                Address = feature.Properties.PlaceFormatted?.Trim() ?? string.Empty,
                Display = GetDisplay(feature)
            })
            .ToArray() ?? [];
    }

    public async Task<MapPlaceDetailResponse?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default)
    {
        var response = await GetGeocodingResponseAsync(
            placeId,
            1,
            false,
            cancellationToken);
        var feature = response?.Features.FirstOrDefault();
        if (feature is null)
        {
            return null;
        }

        var coordinates = feature.Properties.Coordinates;
        var longitude = coordinates?.Longitude ?? feature.Geometry.Coordinates.ElementAtOrDefault(0);
        var latitude = coordinates?.Latitude ?? feature.Geometry.Coordinates.ElementAtOrDefault(1);
        var context = feature.Properties.Context;

        return new MapPlaceDetailResponse
        {
            Display = GetDisplay(feature),
            Name = GetName(feature),
            Address = feature.Properties.FullAddress?.Trim() ?? GetDisplay(feature),
            Street = context?.Street?.Name?.Trim() ?? string.Empty,
            Ward = context?.Neighborhood?.Name?.Trim()
                ?? context?.Locality?.Name?.Trim()
                ?? string.Empty,
            District = context?.District?.Name?.Trim() ?? string.Empty,
            City = context?.Place?.Name?.Trim()
                ?? context?.Region?.Name?.Trim()
                ?? string.Empty,
            Latitude = latitude,
            Longitude = longitude
        };
    }

    private async Task<MapboxGeocodingResponse?> GetGeocodingResponseAsync(
        string query,
        int limit,
        bool autocomplete,
        CancellationToken cancellationToken)
    {
        var token = _options.AccessToken.Trim();
        if (!token.StartsWith("pk.", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Mapbox:AccessToken must be a public token starting with 'pk.'.");
        }

        var requestUri =
            $"search/geocode/v6/forward?q={Uri.EscapeDataString(query)}" +
            $"&access_token={Uri.EscapeDataString(token)}" +
            $"&limit={limit}&autocomplete={autocomplete.ToString().ToLowerInvariant()}" +
            "&country=vn&language=vi";
        return await _httpClient.GetFromJsonAsync<MapboxGeocodingResponse>(
            requestUri,
            cancellationToken);
    }

    private static string GetPlaceId(MapboxFeature feature) =>
        (feature.Properties.MapboxId ?? feature.Id ?? string.Empty).Trim();

    private static string GetName(MapboxFeature feature) =>
        (feature.Properties.NamePreferred ?? feature.Properties.Name ?? string.Empty).Trim();

    private static string GetDisplay(MapboxFeature feature) =>
        (feature.Properties.FullAddress
            ?? string.Join(", ", new[]
            {
                GetName(feature),
                feature.Properties.PlaceFormatted?.Trim()
            }.Where(value => !string.IsNullOrWhiteSpace(value))))
        .Trim();

    private sealed class MapboxGeocodingResponse
    {
        [JsonPropertyName("features")]
        public MapboxFeature[] Features { get; init; } = [];
    }

    private sealed class MapboxFeature
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("geometry")]
        public MapboxGeometry Geometry { get; init; } = new();

        [JsonPropertyName("properties")]
        public MapboxProperties Properties { get; init; } = new();
    }

    private sealed class MapboxGeometry
    {
        [JsonPropertyName("coordinates")]
        public double[] Coordinates { get; init; } = [];
    }

    private sealed class MapboxProperties
    {
        [JsonPropertyName("mapbox_id")]
        public string? MapboxId { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("name_preferred")]
        public string? NamePreferred { get; init; }

        [JsonPropertyName("place_formatted")]
        public string? PlaceFormatted { get; init; }

        [JsonPropertyName("full_address")]
        public string? FullAddress { get; init; }

        [JsonPropertyName("coordinates")]
        public MapboxCoordinates? Coordinates { get; init; }

        [JsonPropertyName("context")]
        public MapboxContext? Context { get; init; }
    }

    private sealed class MapboxCoordinates
    {
        [JsonPropertyName("longitude")]
        public double Longitude { get; init; }

        [JsonPropertyName("latitude")]
        public double Latitude { get; init; }
    }

    private sealed class MapboxContext
    {
        [JsonPropertyName("street")]
        public MapboxContextItem? Street { get; init; }

        [JsonPropertyName("neighborhood")]
        public MapboxContextItem? Neighborhood { get; init; }

        [JsonPropertyName("locality")]
        public MapboxContextItem? Locality { get; init; }

        [JsonPropertyName("district")]
        public MapboxContextItem? District { get; init; }

        [JsonPropertyName("place")]
        public MapboxContextItem? Place { get; init; }

        [JsonPropertyName("region")]
        public MapboxContextItem? Region { get; init; }
    }

    private sealed class MapboxContextItem
    {
        [JsonPropertyName("name")]
        public string? Name { get; init; }
    }
}
