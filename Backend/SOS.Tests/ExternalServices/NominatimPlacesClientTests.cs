using System.Net;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Nominatim;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class NominatimPlacesClientTests
{
    [TestMethod]
    public async Task SearchAndDetail_MapVietnamesePoiResponse()
    {
        const string responseJson = """
            [
              {
                "osm_type": "node",
                "osm_id": 12345,
                "lat": "21.0285",
                "lon": "105.8542",
                "name": "FPT Shop",
                "display_name": "FPT Shop, Phố Trần Quốc Hoàn, Phường Cầu Giấy, Hà Nội, Việt Nam",
                "namedetails": {
                  "name": "FPT Shop",
                  "name:vi": "FPT Shop"
                },
                "address": {
                  "road": "Phố Trần Quốc Hoàn",
                  "ward": "Phường Cầu Giấy",
                  "city": "Hà Nội"
                }
              }
            ]
            """;
        using var httpClient = new HttpClient(new JsonHandler(responseJson))
        {
            BaseAddress = new Uri("https://nominatim.example/")
        };
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 20 });
        var client = new NominatimPlacesClient(
            httpClient,
            Options.Create(new NominatimOptions { CacheMinutes = 60 }),
            TimeProvider.System,
            new MemoryPlaceSearchCache(cache));

        var suggestions = await client.SearchAsync("FPT");
        var detail = await client.GetDetailAsync(suggestions[0].RefId);

        Assert.AreEqual(1, suggestions.Count);
        Assert.AreEqual("osm:N12345", suggestions[0].RefId);
        Assert.AreEqual("FPT Shop", suggestions[0].Name);
        Assert.IsNotNull(detail);
        Assert.AreEqual("Phố Trần Quốc Hoàn", detail.Street);
        Assert.AreEqual("Phường Cầu Giấy", detail.Ward);
        Assert.AreEqual("Hà Nội", detail.City);
        Assert.AreEqual(21.0285, detail.Latitude, 0.000001);
        Assert.AreEqual(105.8542, detail.Longitude, 0.000001);
    }

    [TestMethod]
    public async Task Search_RepeatedQuery_UsesCache()
    {
        const string responseJson = """
            [
              {
                "osm_type": "node",
                "osm_id": 12345,
                "lat": "21.0285",
                "lon": "105.8542",
                "name": "FPT Shop",
                "display_name": "FPT Shop, Hà Nội"
              }
            ]
            """;
        var handler = new JsonHandler(responseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://nominatim.example/")
        };
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 20 });
        var client = new NominatimPlacesClient(
            httpClient,
            Options.Create(new NominatimOptions { CacheMinutes = 60 }),
            TimeProvider.System,
            new MemoryPlaceSearchCache(cache));

        var first = await client.SearchAsync("FPT");
        var second = await client.SearchAsync(" fpt ");

        Assert.AreEqual(1, handler.RequestCount);
        Assert.AreEqual(first[0].RefId, second[0].RefId);
    }

    private sealed class JsonHandler : HttpMessageHandler
    {
        private readonly string _json;

        public JsonHandler(string json)
        {
            _json = json;
        }

        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_json, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
