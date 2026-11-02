using System.Net;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Mapbox;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class MapboxDirectionsClientTests
{
    [TestMethod]
    public async Task GetRouteAsync_RequestsStepsAndMapsGeometryDurationAndManeuvers()
    {
        const string responseJson = """
            {
              "code": "Ok",
              "routes": [{
                "geometry": {
                  "type": "LineString",
                  "coordinates": [[106.0, 10.0], [106.1, 10.1]]
                },
                "distance": 1500,
                "duration": 600,
                "legs": [{
                  "steps": [{
                    "distance": 500,
                    "duration": 120,
                    "name": "Example road",
                    "maneuver": {
                      "instruction": "Turn right",
                      "type": "turn",
                      "modifier": "right",
                      "location": [106.05, 10.05]
                    }
                  }]
                }]
              }]
            }
            """;
        var handler = new RecordingHandler(responseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.mapbox.com/")
        };
        var client = new MapboxDirectionsClient(
            httpClient,
            Options.Create(new MapboxOptions { AccessToken = "pk.test" }));

        var route = await client.GetRouteAsync(10.0, 106.0, 10.1, 106.1, "driving");

        Assert.IsNotNull(route);
        StringAssert.Contains(handler.LastRequestUri?.AbsolutePath, "/directions/v5/mapbox/driving/");
        StringAssert.Contains(handler.LastRequestUri?.Query, "steps=true");
        StringAssert.Contains(handler.LastRequestUri?.Query, "language=vi");
        Assert.AreEqual(1500, route.DistanceMeters);
        Assert.AreEqual(600, route.DurationSeconds);
        Assert.HasCount(2, route.Coordinates);
        Assert.AreEqual(10.0, route.Coordinates[0].Latitude);
        Assert.AreEqual("Turn right", route.Steps[0].Instruction);
    }

    private sealed class RecordingHandler(string json) : HttpMessageHandler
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
