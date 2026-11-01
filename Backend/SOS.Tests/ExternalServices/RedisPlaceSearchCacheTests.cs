using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Caching;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class RedisPlaceSearchCacheTests
{
    [TestMethod]
    public async Task SetAndGet_RoundTripsSerializedValueThroughDistributedCache()
    {
        var distributed = new TestDistributedCache();
        var writer = CreateCache(distributed);
        var reader = CreateCache(distributed);

        await writer.SetAsync("place", new CacheValue { Name = "FPT Shop" }, TimeSpan.FromMinutes(1));
        var value = await reader.GetAsync<CacheValue>("place");

        Assert.IsNotNull(value);
        Assert.AreEqual("FPT Shop", value.Name);
    }

    [TestMethod]
    public async Task RedisReadFailure_IsTreatedAsCacheMiss()
    {
        var cache = CreateCache(new ThrowingDistributedCache());

        var value = await cache.GetAsync<CacheValue>("place");

        Assert.IsNull(value);
    }

    [TestMethod]
    public async Task RedisWriteFailure_DoesNotFailTheSearchFlow()
    {
        var cache = CreateCache(new ThrowingDistributedCache());

        await cache.SetAsync(
            "place",
            new CacheValue { Name = "FPT Shop" },
            TimeSpan.FromMinutes(1));
    }

    private static RedisPlaceSearchCache CreateCache(IDistributedCache distributedCache) =>
        new(
            distributedCache,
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

internal sealed class TestDistributedCache : IDistributedCache
{
    private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);

    public byte[]? Get(string key) =>
        _values.TryGetValue(key, out var value) ? value.ToArray() : null;

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(Get(key));
    }

    public void Refresh(string key)
    {
    }

    public Task RefreshAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public void Remove(string key) => _values.Remove(key);

    public Task RemoveAsync(string key, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        Remove(key);
        return Task.CompletedTask;
    }

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
        _values[key] = value.ToArray();

    public Task SetAsync(
        string key,
        byte[] value,
        DistributedCacheEntryOptions options,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        Set(key, value, options);
        return Task.CompletedTask;
    }
}
