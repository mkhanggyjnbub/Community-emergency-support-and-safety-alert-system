using System.Text.Json;
using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.Shared.Contracts.Map;
using SOS.Shared.Exceptions;

namespace SOS.DAL.ExternalServices.Places;

public sealed class HybridMapPlacesClient : IMapPlacesClient
{
    private const int ResultLimit = 15;
    private readonly IReadOnlyList<IMapPlacesProvider> _providers;
    private readonly ILogger<HybridMapPlacesClient> _logger;

    public HybridMapPlacesClient(
        IEnumerable<IMapPlacesProvider> providers,
        ILogger<HybridMapPlacesClient> logger)
    {
        _providers = providers.Where(provider => provider.IsEnabled).ToArray();
        _logger = logger;
    }

    public async Task<IReadOnlyList<MapPlaceSuggestionResponse>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var attempts = await Task.WhenAll(_providers.Select(provider =>
            TrySearchAsync(provider, query, cancellationToken)));
        var successfulAttempts = attempts.Where(attempt => attempt.Succeeded).ToArray();
        if (successfulAttempts.Length == 0)
        {
            throw new ExternalServiceUnavailableException(
                "All configured location search providers are unavailable.");
        }

        return successfulAttempts
            .SelectMany(attempt => attempt.Results)
            .DistinctBy(result => Normalize(result.Display), StringComparer.OrdinalIgnoreCase)
            .Take(ResultLimit)
            .ToArray();
    }

    public async Task<MapPlaceDetailResponse?> GetDetailAsync(
        string placeId,
        CancellationToken cancellationToken = default)
    {
        var provider = _providers.FirstOrDefault(candidate =>
            candidate.CanHandleReference(placeId));
        if (provider is null)
        {
            return null;
        }

        try
        {
            return await provider.GetDetailAsync(placeId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsProviderFailure(exception))
        {
            _logger.LogWarning(
                exception,
                "{Provider} place detail lookup is unavailable.",
                provider.Name);
            throw new ExternalServiceUnavailableException(
                $"{provider.Name} place detail lookup is unavailable.",
                exception);
        }
    }

    private async Task<SearchAttempt> TrySearchAsync(
        IMapPlacesProvider provider,
        string query,
        CancellationToken cancellationToken)
    {
        try
        {
            var results = await provider.SearchAsync(query, cancellationToken);
            return new SearchAttempt(true, results);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (IsProviderFailure(exception))
        {
            _logger.LogWarning(exception, "{Provider} place search is unavailable.", provider.Name);
            return new SearchAttempt(false, []);
        }
    }

    private static bool IsProviderFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException or JsonException;

    private static string Normalize(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();

    private sealed record SearchAttempt(
        bool Succeeded,
        IReadOnlyList<MapPlaceSuggestionResponse> Results);
}
