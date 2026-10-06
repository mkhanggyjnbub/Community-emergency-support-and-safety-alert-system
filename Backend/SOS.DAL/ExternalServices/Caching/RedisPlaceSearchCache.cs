using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class RedisPlaceSearchCache : IPlaceSearchCache
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IDistributedCache _distributedCache;
    private readonly MemoryPlaceSearchCache _memoryFallback;
    private readonly ILogger<RedisPlaceSearchCache> _logger;

    public RedisPlaceSearchCache(
        IDistributedCache distributedCache,
        MemoryPlaceSearchCache memoryFallback,
        ILogger<RedisPlaceSearchCache> logger)
    {
        _distributedCache = distributedCache;
        _memoryFallback = memoryFallback;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            var payload = await _distributedCache.GetAsync(key, cancellationToken);
            if (payload is not null)
            {
                var value = JsonSerializer.Deserialize<T>(payload, SerializerOptions);
                if (value is not null)
                {
                    return value;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Redis place-search cache read failed; using the local fallback cache.");
        }

        return await _memoryFallback.GetAsync<T>(key, cancellationToken);
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
        where T : class
    {
        await _memoryFallback.SetAsync(key, value, lifetime, cancellationToken);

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
            _logger.LogWarning(exception, "Redis place-search cache write failed; the local fallback cache remains available.");
        }
    }
}
