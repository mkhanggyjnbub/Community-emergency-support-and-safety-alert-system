using Microsoft.Extensions.Caching.Memory;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Caching;

public sealed class MemoryPlaceSearchCache : IPlaceSearchCache
{
    private readonly IMemoryCache _cache;

    public MemoryPlaceSearchCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_cache.TryGetValue(key, out T? value) ? value : null);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        _cache.Set(
            key,
            value,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = lifetime,
                Size = 1
            });
        return Task.CompletedTask;
    }
}
