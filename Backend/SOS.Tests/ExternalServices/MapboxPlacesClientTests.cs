using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Mapbox;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class MapboxPlacesClientTests
{
    [TestMethod]
    public async Task SearchAsync_RestrictsResultsToVietnam()
    {
        const string responseJson = """
            {
              "features": [
                {
                  "id": "place.123",
                  "geometry": { "coordinates": [106.7219, 10.7950] },
                  "properties": {
                    "mapbox_id": "place.123",
                    "name": "Landmark 81",
                    "place_formatted": "Thành phố Hồ Chí Minh, Việt Nam",
                    "full_address": "Landmark 81, Thành phố Hồ Chí Minh, Việt Nam"
                  }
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
        StringAssert.Contains(handler.LastRequestUri?.Query, "country=vn");
        Assert.AreEqual("Landmark 81", results[0].Name);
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
