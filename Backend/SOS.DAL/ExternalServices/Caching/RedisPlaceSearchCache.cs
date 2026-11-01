using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisPlaceSearchCache : IPlaceSearchCache
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IDistributedCache _distributedCache;
    private readonly ILogger<RedisPlaceSearchCache> _logger;

    public RedisPlaceSearchCache(
        IDistributedCache distributedCache,
        ILogger<RedisPlaceSearchCache> logger)
    {
        _distributedCache = distributedCache;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            var payload = await _distributedCache.GetAsync(key, cancellationToken);
            return payload is null
                ? null
                : JsonSerializer.Deserialize<T>(payload, SerializerOptions);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Redis place-search cache read failed; treating the request as a cache miss.");
            return null;
        }
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);
            await _distributedCache.SetAsync(
                key,
                payload,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = lifetime
                },
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Redis place-search cache write failed; continuing without caching the result.");
        }
    }
}
