using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Nominatim;

public sealed class NominatimPlacesClient : IMapPlacesProvider
{
    private const string ReferencePrefix = "osm:";
    private static readonly string[] VietnamesePlaceTypePrefixes =
    [
        "trường đại học ", "đại học ", "trường cao đẳng ", "cao đẳng ",
        "trường học ", "bệnh viện ", "phòng khám ", "nhà hàng ", "quán ăn ",
        "quán cà phê ", "cà phê ", "khách sạn ", "siêu thị ", "cửa hàng ",
        "nhà thuốc ", "trạm xăng ", "cây xăng ", "sân bay ", "bến xe "
    ];
    private static readonly SemaphoreSlim RequestGate = new(1, 1);
    private static DateTimeOffset _lastRequestStartedAt = DateTimeOffset.MinValue;

    private readonly HttpClient _httpClient;
    private readonly NominatimOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly IPlaceSearchCache _cache;

    public NominatimPlacesClient(
        HttpClient httpClient,
        IOptions<NominatimOptions> options,
        TimeProvider timeProvider,
        IPlaceSearchCache cache)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _timeProvider = timeProvider;
        _cache = cache;
    }

    public string Name => "OpenStreetMap Nominatim";

    public bool IsEnabled => _options.Enabled;

    public bool CanHandleReference(string placeId) =>
        placeId.StartsWith(ReferencePrefix, StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return [];
        }

        var cacheKey = SearchCacheKey(query.Trim().ToLowerInvariant());
        var cached = await _cache.GetAsync<MapPlaceSuggestionData[]>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var places = await SearchPlacesAsync(query, cancellationToken);
        var fallbackQuery = BuildVietnamesePlaceFallbackQuery(query);
        if (places.Length == 0 && fallbackQuery is not null)
        {
            places = await SearchPlacesAsync(fallbackQuery, cancellationToken);
        }

        var results = places
            .Select(ToSuggestion)
            .Where(result => !string.IsNullOrWhiteSpace(result.RefId))
            .ToArray();

        await SetCachedAsync(cacheKey, results, cancellationToken);
        return results;
    }

    private async Task<NominatimPlace[]> SearchPlacesAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var requestUri =
            $"search?q={Uri.EscapeDataString(query)}" +
            "&format=jsonv2&addressdetails=1&namedetails=1" +
            "&limit=10&countrycodes=vn&accept-language=vi";
        return await GetAsync<NominatimPlace[]>(requestUri, cancellationToken) ?? [];
    }

    private static string? BuildVietnamesePlaceFallbackQuery(string query)
    {
        var normalized = string.Join(
            ' ',
            query.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var prefix = VietnamesePlaceTypePrefixes.FirstOrDefault(candidate =>
            normalized.StartsWith(candidate, StringComparison.OrdinalIgnoreCase));
        if (prefix is null) return null;

        var fallback = normalized[prefix.Length..].Trim();
        return fallback.Length >= 2 ? fallback : null;
    }

    public async Task<MapPlaceDetailData?> GetDetailAsync(
        string refId,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || !CanHandleReference(refId))
        {
            return null;
        }

        var cacheKey = DetailCacheKey(refId);
        var cached = await _cache.GetAsync<MapPlaceDetailData>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var osmId = refId[ReferencePrefix.Length..];
        var requestUri =
            $"lookup?osm_ids={Uri.EscapeDataString(osmId)}" +
            "&format=jsonv2&addressdetails=1&namedetails=1&accept-language=vi";
        var places = await GetAsync<NominatimPlace[]>(requestUri, cancellationToken) ?? [];
        var detail = places.Select(ToDetail).FirstOrDefault();
        if (detail is not null)
        {
            await SetCachedAsync(cacheKey, detail, cancellationToken);
        }
        return detail;
    }

    private async Task<T?> GetAsync<T>(string requestUri, CancellationToken cancellationToken)
    {
        await RequestGate.WaitAsync(cancellationToken);
        try
        {
            var now = _timeProvider.GetUtcNow();
            var waitTime = TimeSpan.FromSeconds(1) - (now - _lastRequestStartedAt);
            if (waitTime > TimeSpan.Zero)
            {
                await Task.Delay(waitTime, _timeProvider, cancellationToken);
            }

            _lastRequestStartedAt = _timeProvider.GetUtcNow();
            return await _httpClient.GetFromJsonAsync<T>(requestUri, cancellationToken);
        }
        finally
        {
            RequestGate.Release();
        }
    }

    private Task SetCachedAsync<T>(
        string key,
        T value,
        CancellationToken cancellationToken)
        where T : class
    {
        var minutes = Math.Clamp(_options.CacheMinutes, 1, 1440);
        return _cache.SetAsync(
            key,
            value,
            TimeSpan.FromMinutes(minutes),
            cancellationToken);
    }

    private static string SearchCacheKey(string query) => $"nominatim:search:vn-v3:{Hash(query)}";

    private static string DetailCacheKey(string refId) => $"nominatim:detail:{Hash(refId)}";

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static MapPlaceSuggestionData ToSuggestion(NominatimPlace place)
    {
        var name = GetName(place);
        var display = place.DisplayName.Trim();
        return new MapPlaceSuggestionData
        {
            RefId = GetReference(place),
            Name = name,
            Address = RemoveLeadingName(display, name),
            Display = display
        };
    }

    private static MapPlaceDetailData ToDetail(NominatimPlace place)
    {
        var address = place.Address;
        return new MapPlaceDetailData
        {
            Display = place.DisplayName.Trim(),
            Name = GetName(place),
            Address = place.DisplayName.Trim(),
            Street = First(address?.Road, address?.Pedestrian),
            Ward = First(
                address?.Ward,
                address?.Suburb,
                address?.Quarter,
                address?.Neighbourhood,
                address?.Village),
            District = First(address?.CityDistrict, address?.District, address?.County),
            City = First(address?.City, address?.Town, address?.State),
            Latitude = ParseCoordinate(place.Latitude),
            Longitude = ParseCoordinate(place.Longitude)
        };
    }

    private static string GetReference(NominatimPlace place)
    {
        var type = place.OsmType?.Trim().ToLowerInvariant() switch
        {
            "node" => "N",
            "way" => "W",
            "relation" => "R",
            _ => string.Empty
        };
        return string.IsNullOrWhiteSpace(type) || place.OsmId is null
            ? string.Empty
            : $"{ReferencePrefix}{type}{place.OsmId.Value}";
    }

    private static string GetName(NominatimPlace place)
    {
        if (place.NameDetails is not null)
        {
            if (place.NameDetails.TryGetValue("name:vi", out var vietnameseName) &&
                !string.IsNullOrWhiteSpace(vietnameseName))
            {
                return vietnameseName.Trim();
            }

            if (place.NameDetails.TryGetValue("name", out var name) &&
                !string.IsNullOrWhiteSpace(name))
            {
                return name.Trim();
            }
        }

        if (!string.IsNullOrWhiteSpace(place.Name))
        {
            return place.Name.Trim();
        }

        return place.DisplayName.Split(',', 2)[0].Trim();
    }

    private static string RemoveLeadingName(string display, string name)
    {
        var prefix = $"{name},";
        return display.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? display[prefix.Length..].Trim()
            : display;
    }

    private static string First(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? string.Empty;

    private static double ParseCoordinate(string? value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var coordinate)
            ? coordinate
            : double.NaN;

    private sealed class NominatimPlace
    {
        [JsonPropertyName("osm_type")]
        public string? OsmType { get; init; }

        [JsonPropertyName("osm_id")]
        public long? OsmId { get; init; }

        [JsonPropertyName("lat")]
        public string? Latitude { get; init; }

        [JsonPropertyName("lon")]
        public string? Longitude { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("display_name")]
        public string DisplayName { get; init; } = string.Empty;

        [JsonPropertyName("namedetails")]
        public Dictionary<string, string>? NameDetails { get; init; }

        [JsonPropertyName("address")]
        public NominatimAddress? Address { get; init; }
    }

    private sealed class NominatimAddress
    {
        [JsonPropertyName("road")]
        public string? Road { get; init; }

        [JsonPropertyName("pedestrian")]
        public string? Pedestrian { get; init; }

        [JsonPropertyName("ward")]
        public string? Ward { get; init; }

        [JsonPropertyName("suburb")]
        public string? Suburb { get; init; }

        [JsonPropertyName("quarter")]
        public string? Quarter { get; init; }

        [JsonPropertyName("neighbourhood")]
        public string? Neighbourhood { get; init; }

        [JsonPropertyName("village")]
        public string? Village { get; init; }

        [JsonPropertyName("city_district")]
        public string? CityDistrict { get; init; }

        [JsonPropertyName("district")]
        public string? District { get; init; }

        [JsonPropertyName("county")]
        public string? County { get; init; }

        [JsonPropertyName("city")]
        public string? City { get; init; }

        [JsonPropertyName("town")]
        public string? Town { get; init; }

        [JsonPropertyName("state")]
        public string? State { get; init; }
    }
}
