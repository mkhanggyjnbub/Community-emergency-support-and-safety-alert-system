using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Caching;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class RedisPlaceSearchCacheTests
{
    [TestMethod]
    public async Task SetAndGet_RoundTripsSerializedValueThroughDistributedCache()
    {
        var distributed = new MemoryDistributedCache(
            Options.Create(new MemoryDistributedCacheOptions()));
        using var writerMemory = CreateMemoryCache();
        using var readerMemory = CreateMemoryCache();
        var writer = CreateCache(distributed, writerMemory);
        var reader = CreateCache(distributed, readerMemory);

        await writer.SetAsync("place", new CacheValue { Name = "FPT Shop" }, TimeSpan.FromMinutes(1));
        var value = await reader.GetAsync<CacheValue>("place");

        Assert.IsNotNull(value);
        Assert.AreEqual("FPT Shop", value.Name);
    }

    [TestMethod]
    public async Task RedisFailure_UsesMemoryFallback()
    {
        using var memory = CreateMemoryCache();
        var cache = CreateCache(new ThrowingDistributedCache(), memory);

        await cache.SetAsync("place", new CacheValue { Name = "FPT Shop" }, TimeSpan.FromMinutes(1));
        var value = await cache.GetAsync<CacheValue>("place");

        Assert.IsNotNull(value);
        Assert.AreEqual("FPT Shop", value.Name);
    }

    private static MemoryCache CreateMemoryCache() =>
        new(new MemoryCacheOptions { SizeLimit = 20 });

    private static RedisPlaceSearchCache CreateCache(
        IDistributedCache distributedCache,
        IMemoryCache memoryCache) =>
        new(
            distributedCache,
            new MemoryPlaceSearchCache(memoryCache),
            NullLogger<RedisPlaceSearchCache>.Instance);

    private sealed class CacheValue
    {
        public string Name { get; init; } = string.Empty;
    }

    private sealed class ThrowingDistributedCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw new InvalidOperationException("Redis unavailable.");

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
            Task.FromException<byte[]?>(new InvalidOperationException("Redis unavailable."));

        public void Refresh(string key) => throw new InvalidOperationException("Redis unavailable.");

        public Task RefreshAsync(string key, CancellationToken token = default) =>
            Task.FromException(new InvalidOperationException("Redis unavailable."));

        public void Remove(string key) => throw new InvalidOperationException("Redis unavailable.");

        public Task RemoveAsync(string key, CancellationToken token = default) =>
            Task.FromException(new InvalidOperationException("Redis unavailable."));

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            throw new InvalidOperationException("Redis unavailable.");

        public Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default) =>
            Task.FromException(new InvalidOperationException("Redis unavailable."));
    }
}
