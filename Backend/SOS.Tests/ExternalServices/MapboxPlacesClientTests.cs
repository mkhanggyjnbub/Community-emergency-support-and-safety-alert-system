using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Mapbox;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class MapboxPlacesClientTests
{
    [TestMethod]
    [TestCategory("UT368-01")]
    public async Task UT368_01_SearchAsync_SearchAsyncUsesPoiCapableSearchBoxAndRestrictsResultsToVietnam_SearchAsyncUsesPoiCapableSearchBoxAndRestrictsResultsToVietnam()
    {
        const string responseJson = """
            {
              "suggestions": [
                {
                  "mapbox_id": "poi.123",
                  "name": "Landmark 81",
                  "feature_type": "poi",
                  "place_formatted": "Ho Chi Minh City, Vietnam",
                  "full_address": "Landmark 81, Ho Chi Minh City, Vietnam"
                }
              ]
            }
            """;
        var handler = new RecordingJsonHandler(responseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.mapbox.com/")
        };
        var client = new MapboxPlacesClient(
            httpClient,
            Options.Create(new MapboxOptions { AccessToken = "pk.test" }));

        var results = await client.SearchAsync("Hanoi Opera House");

        Assert.HasCount(1, results);
        StringAssert.Contains(handler.LastRequestUri?.AbsolutePath, "/search/searchbox/v1/suggest");
        StringAssert.Contains(handler.LastRequestUri?.Query, "country=VN");
        StringAssert.Contains(handler.LastRequestUri?.Query, "session_token=");
        StringAssert.StartsWith(results[0].RefId, "mapbox-search:");
        Assert.AreEqual("Landmark 81", results[0].Name);
    }

    [TestMethod]
    [TestCategory("UT367-01")]
    public async Task UT367_01_ReverseGeocodeAsync_ReverseGeocodeAsyncUsesReverseEndpointAndMapsAddress_ReverseGeocodeAsyncUsesReverseEndpointAndMapsAddress()
    {
        const string responseJson = """
            {
              "features": [{
                "geometry": { "coordinates": [105.78, 10.03] },
                "properties": {
                  "name": "Can Tho",
                  "full_address": "Can Tho, Vietnam"
                }
              }]
            }
            """;
        var handler = new RecordingJsonHandler(responseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.mapbox.com/")
        };
        var client = new MapboxPlacesClient(
            httpClient,
            Options.Create(new MapboxOptions { AccessToken = "pk.test" }));

        var result = await client.ReverseGeocodeAsync(10.03, 105.78);

        Assert.IsNotNull(result);
        Assert.AreEqual("Can Tho, Vietnam", result.Address);
        StringAssert.Contains(handler.LastRequestUri?.AbsolutePath, "/search/geocode/v6/reverse");
        StringAssert.Contains(handler.LastRequestUri?.Query, "latitude=10.03");
        StringAssert.Contains(handler.LastRequestUri?.Query, "longitude=105.78");
    }

    private sealed class RecordingJsonHandler(string json) : HttpMessageHandler
    {
        public Uri? LastRequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
