using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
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
        var handler = new JsonHandler(responseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://nominatim.example/")
        };
        var client = new NominatimPlacesClient(
            httpClient,
            Options.Create(new NominatimOptions { CacheMinutes = 60 }),
            TimeProvider.System,
            CreateCache());

        var suggestions = await client.SearchAsync("FPT");
        StringAssert.Contains(handler.LastRequestUri?.Query, "countrycodes=vn");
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
        var client = new NominatimPlacesClient(
            httpClient,
            Options.Create(new NominatimOptions { CacheMinutes = 60 }),
            TimeProvider.System,
            CreateCache());

        var first = await client.SearchAsync("FPT");
        var second = await client.SearchAsync(" fpt ");

        Assert.AreEqual(1, handler.RequestCount);
        Assert.AreEqual(first[0].RefId, second[0].RefId);
    }

    [TestMethod]
    public async Task Search_VietnamesePlaceTypePrefixFallsBackToSpecificName()
    {
        const string poiResponseJson = """
            [
              {
                "osm_type": "way",
                "osm_id": 1157134865,
                "lat": "10.0134901",
                "lon": "105.7317153",
                "name": "Trường Đại học FPT Cần Thơ",
                "display_name": "Trường Đại học FPT Cần Thơ, Thành phố Cần Thơ, Việt Nam"
              }
            ]
            """;
        var handler = new JsonHandler("[]", poiResponseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://nominatim.example/")
        };
        var client = new NominatimPlacesClient(
            httpClient,
            Options.Create(new NominatimOptions { CacheMinutes = 60 }),
            TimeProvider.System,
            CreateCache());

        var results = await client.SearchAsync("đại học fpt cần thơ");

        Assert.AreEqual(2, handler.RequestCount);
        Assert.HasCount(1, results);
        Assert.AreEqual("Trường Đại học FPT Cần Thơ", results[0].Name);
        StringAssert.Contains(handler.RequestUris[1].Query, "q=fpt%20c%E1%BA%A7n%20th%C6%A1");
        StringAssert.Contains(handler.RequestUris[1].Query, "countrycodes=vn");
    }

    private static RedisPlaceSearchCache CreateCache() =>
        new(
            new TestDistributedCache(),
            NullLogger<RedisPlaceSearchCache>.Instance);

    private sealed class JsonHandler : HttpMessageHandler
    {
        private readonly string[] _responses;

        public JsonHandler(params string[] responses)
        {
            _responses = responses;
        }

        public int RequestCount { get; private set; }
        public Uri? LastRequestUri { get; private set; }
        public List<Uri> RequestUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            LastRequestUri = request.RequestUri;
            if (request.RequestUri is not null) RequestUris.Add(request.RequestUri);
            var response = _responses[Math.Min(RequestCount - 1, _responses.Length - 1)];
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
