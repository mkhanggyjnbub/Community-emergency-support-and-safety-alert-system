using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.Shared.Exceptions;

namespace SOS.DAL.ExternalServices.Mapbox;

public sealed class MapboxPlacesClient : IMapPlacesClient
{
    private const string SearchReferencePrefix = "mapbox-search:";
    private readonly HttpClient _httpClient;
    private readonly MapboxOptions _options;

    public MapboxPlacesClient(HttpClient httpClient, IOptions<MapboxOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var token = GetAccessToken();
            var sessionToken = Guid.NewGuid();
            var requestUri =
                $"search/searchbox/v1/suggest?q={Uri.EscapeDataString(query)}" +
                $"&access_token={Uri.EscapeDataString(token)}" +
                $"&session_token={sessionToken:D}" +
                "&limit=10&country=VN&language=vi";
            var response = await _httpClient.GetFromJsonAsync<MapboxSuggestResponse>(
                requestUri,
                cancellationToken);

            return response?.Suggestions
                .Where(suggestion => !string.IsNullOrWhiteSpace(suggestion.MapboxId))
                .Select(suggestion => new MapPlaceSuggestionData
                {
                    RefId = BuildSearchReference(sessionToken, suggestion.MapboxId!),
                    Name = GetName(suggestion),
                    Address = suggestion.PlaceFormatted?.Trim() ?? string.Empty,
                    Display = GetDisplay(suggestion)
                })
                .ToArray() ?? [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            throw new ExternalServiceUnavailableException("Mapbox place search is unavailable.", exception);
        }
    }

    public async Task<MapPlaceDetailData?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (TryParseSearchReference(placeId, out var sessionToken, out var mapboxId))
            {
                return await GetSearchBoxDetailAsync(mapboxId, sessionToken, cancellationToken);
            }

            // Keep resolving old Mapbox references that may still exist in an already-open browser tab.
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

            return new MapPlaceDetailData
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            throw new ExternalServiceUnavailableException("Mapbox place detail lookup is unavailable.", exception);
        }
    }

    public async Task<MapPlaceDetailData?> ReverseGeocodeAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var token = GetAccessToken();
            var requestUri =
                "search/geocode/v6/reverse" +
                $"?longitude={longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                $"&latitude={latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                $"&access_token={Uri.EscapeDataString(token)}" +
                "&language=vi&limit=1";
            var response = await _httpClient.GetFromJsonAsync<MapboxGeocodingResponse>(
                requestUri,
                cancellationToken);
            var feature = response?.Features.FirstOrDefault();
            return feature is null ? null : ToPlaceDetail(feature, latitude, longitude);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            throw new ExternalServiceUnavailableException(
                "Mapbox reverse geocoding is unavailable.",
                exception);
        }
    }

    private async Task<MapboxGeocodingResponse?> GetGeocodingResponseAsync(
        string query,
        int limit,
        bool autocomplete,
        CancellationToken cancellationToken)
    {
        var token = GetAccessToken();

        var requestUri =
            $"search/geocode/v6/forward?q={Uri.EscapeDataString(query)}" +
            $"&access_token={Uri.EscapeDataString(token)}" +
            $"&limit={limit}&autocomplete={autocomplete.ToString().ToLowerInvariant()}" +
            "&country=vn&language=vi";
        return await _httpClient.GetFromJsonAsync<MapboxGeocodingResponse>(
            requestUri,
            cancellationToken);
    }

    private async Task<MapPlaceDetailData?> GetSearchBoxDetailAsync(
        string mapboxId,
        Guid sessionToken,
        CancellationToken cancellationToken)
    {
        var token = GetAccessToken();
        var requestUri =
            $"search/searchbox/v1/retrieve/{Uri.EscapeDataString(mapboxId)}" +
            $"?access_token={Uri.EscapeDataString(token)}" +
            $"&session_token={sessionToken:D}";
        var response = await _httpClient.GetFromJsonAsync<MapboxGeocodingResponse>(
            requestUri,
            cancellationToken);
        var feature = response?.Features.FirstOrDefault();
        if (feature is null)
        {
            return null;
        }

        return ToPlaceDetail(feature);
    }

    private static MapPlaceDetailData ToPlaceDetail(
        MapboxFeature feature,
        double fallbackLatitude = 0,
        double fallbackLongitude = 0)
    {
        var coordinates = feature.Properties.Coordinates;
        var longitude = coordinates?.Longitude
            ?? feature.Geometry.Coordinates.ElementAtOrDefault(0);
        var latitude = coordinates?.Latitude
            ?? feature.Geometry.Coordinates.ElementAtOrDefault(1);
        if (feature.Geometry.Coordinates.Length < 2 && coordinates is null)
        {
            latitude = fallbackLatitude;
            longitude = fallbackLongitude;
        }

        var context = feature.Properties.Context;
        return new MapPlaceDetailData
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

    private string GetAccessToken()
    {
        var token = _options.AccessToken.Trim();
        if (!token.StartsWith("pk.", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Mapbox:AccessToken must be a public token starting with 'pk.'.");
        }

        return token;
    }

    private static string BuildSearchReference(Guid sessionToken, string mapboxId) =>
        $"{SearchReferencePrefix}{sessionToken:D}:{mapboxId}";

    private static bool TryParseSearchReference(
        string reference,
        out Guid sessionToken,
        out string mapboxId)
    {
        sessionToken = Guid.Empty;
        mapboxId = string.Empty;
        if (!reference.StartsWith(SearchReferencePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var value = reference[SearchReferencePrefix.Length..];
        var separatorIndex = value.IndexOf(':');
        if (separatorIndex <= 0 ||
            !Guid.TryParse(value[..separatorIndex], out sessionToken))
        {
            return false;
        }

        mapboxId = value[(separatorIndex + 1)..].Trim();
        return mapboxId.Length > 0;
    }

    private static string GetName(MapboxFeature feature) =>
        (feature.Properties.NamePreferred ?? feature.Properties.Name ?? string.Empty).Trim();

    private static string GetDisplay(MapboxFeature feature) =>
        GetDisplay(feature.Properties);

    private static string GetName(MapboxProperties properties) =>
        (properties.NamePreferred ?? properties.Name ?? string.Empty).Trim();

    private static string GetDisplay(MapboxProperties properties) =>
        (properties.FullAddress
            ?? string.Join(", ", new[]
            {
                GetName(properties),
                properties.PlaceFormatted?.Trim()
            }.Where(value => !string.IsNullOrWhiteSpace(value))))
        .Trim();

    private sealed class MapboxSuggestResponse
    {
        [JsonPropertyName("suggestions")]
        public MapboxProperties[] Suggestions { get; init; } = [];
    }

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
