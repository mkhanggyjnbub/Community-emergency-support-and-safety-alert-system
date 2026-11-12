using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.Shared.Exceptions;

namespace SOS.DAL.ExternalServices.Mapbox;

public sealed class MapboxDirectionsClient : IMapDirectionsClient
{
    private readonly HttpClient _httpClient;
    private readonly MapboxOptions _options;

    public MapboxDirectionsClient(HttpClient httpClient, IOptions<MapboxOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<MapDirectionData?> GetRouteAsync(
        double originLatitude,
        double originLongitude,
        double destinationLatitude,
        double destinationLongitude,
        string profile,
        CancellationToken cancellationToken = default)
    {
        var routes = await GetRoutesInternalAsync(
            originLatitude,
            originLongitude,
            destinationLatitude,
            destinationLongitude,
            profile,
            includeAlternatives: false,
            cancellationToken);
        return routes.FirstOrDefault();
    }

    public Task<IReadOnlyList<MapDirectionData>> GetRoutesAsync(
        double originLatitude,
        double originLongitude,
        double destinationLatitude,
        double destinationLongitude,
        string profile,
        CancellationToken cancellationToken = default) =>
        GetRoutesInternalAsync(
            originLatitude,
            originLongitude,
            destinationLatitude,
            destinationLongitude,
            profile,
            includeAlternatives: true,
            cancellationToken);

    private async Task<IReadOnlyList<MapDirectionData>> GetRoutesInternalAsync(
        double originLatitude,
        double originLongitude,
        double destinationLatitude,
        double destinationLongitude,
        string profile,
        bool includeAlternatives,
        CancellationToken cancellationToken)
    {
        var token = _options.AccessToken.Trim();
        if (!token.StartsWith("pk.", StringComparison.Ordinal))
        {
            throw new ExternalServiceUnavailableException(
                "Mapbox access token is not configured.");
        }

        static string Format(double value) =>
            value.ToString("R", CultureInfo.InvariantCulture);

        var coordinates =
            $"{Format(originLongitude)},{Format(originLatitude)};" +
            $"{Format(destinationLongitude)},{Format(destinationLatitude)}";
        var requestUri =
            $"directions/v5/mapbox/{Uri.EscapeDataString(profile)}/{coordinates}" +
            $"?access_token={Uri.EscapeDataString(token)}" +
            $"&steps=true&geometries=geojson&overview=full&alternatives={includeAlternatives.ToString().ToLowerInvariant()}&language=vi";

        try
        {
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new ExternalServiceUnavailableException(
                    "Mapbox could not calculate the requested route.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken);
            var root = document.RootElement;

            if (string.Equals(ReadString(root, "code"), "NoRoute", StringComparison.OrdinalIgnoreCase))
                return [];

            if (!root.TryGetProperty("routes", out var routes)
                || routes.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException("Missing routes.");
            }

            if (routes.GetArrayLength() == 0) return [];

            return routes.EnumerateArray().Select(ParseRoute).ToArray();
        }
        catch (HttpRequestException exception)
        {
            throw new ExternalServiceUnavailableException(
                "Mapbox Directions is unavailable.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalServiceUnavailableException(
                "Mapbox Directions timed out.", exception);
        }
        catch (JsonException exception)
        {
            throw new ExternalServiceUnavailableException(
                "Mapbox returned an invalid directions response.", exception);
        }
    }

    private static MapDirectionData ParseRoute(JsonElement route)
    {
        var coordinateArray = route.GetProperty("geometry").GetProperty("coordinates");
        var routeCoordinates = new List<MapDirectionCoordinateData>();
        foreach (var point in coordinateArray.EnumerateArray())
        {
            if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() < 2)
                throw new JsonException("Invalid route coordinate.");

            routeCoordinates.Add(new MapDirectionCoordinateData(
                point[1].GetDouble(),
                point[0].GetDouble()));
        }

        if (routeCoordinates.Count < 2)
            throw new JsonException("Invalid route geometry.");

        var steps = new List<MapDirectionStepData>();
        foreach (var leg in route.GetProperty("legs").EnumerateArray())
        {
            foreach (var step in leg.GetProperty("steps").EnumerateArray())
            {
                var maneuver = step.GetProperty("maneuver");
                var location = maneuver.GetProperty("location");
                steps.Add(new MapDirectionStepData(
                    ReadString(maneuver, "instruction"),
                    ReadString(maneuver, "type"),
                    ReadNullableString(maneuver, "modifier"),
                    ReadString(step, "name"),
                    new MapDirectionCoordinateData(
                        location[1].GetDouble(),
                        location[0].GetDouble()),
                    step.GetProperty("distance").GetDouble(),
                    step.GetProperty("duration").GetDouble()));
            }
        }

        if (steps.Count == 0) throw new JsonException("Missing direction steps.");

        return new MapDirectionData(
            routeCoordinates,
            route.GetProperty("distance").GetDouble(),
            route.GetProperty("duration").GetDouble(),
            steps);
    }

    private static string ReadString(JsonElement element, string name) =>
        ReadNullableString(element, name) ?? string.Empty;

    private static string? ReadNullableString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
