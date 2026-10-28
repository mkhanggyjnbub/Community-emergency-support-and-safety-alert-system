using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class MapServiceTests
{
    [TestMethod]
    public void GetProviderConfiguration_ReturnsConfiguredProvider()
    {
        var service = CreateService();

        var configuration = service.GetProviderConfiguration();

        Assert.AreEqual("Mapbox", configuration.Provider);
        Assert.AreEqual("test-key", configuration.ApiKey);
        Assert.IsTrue(configuration.IsConfigured);
    }

    [TestMethod]
    public async Task SearchPlacesAsync_BlankQuery_DoesNotCallProvider()
    {
        var placesClient = new MapPlacesClientStub();
        var service = CreateService(placesClient);

        var results = await service.SearchPlacesAsync(" ");

        Assert.HasCount(0, results);
        Assert.IsNull(placesClient.LastQuery);
    }

    [TestMethod]
    public async Task SearchPlacesAsync_TrimsQueryAndUsesPlaceProvider()
    {
        var placesClient = new MapPlacesClientStub
        {
            Suggestions = [CreateSuggestion("FPT Shop")]
        };
        var service = CreateService(placesClient);

        var results = await service.SearchPlacesAsync("  FPT  ");

        Assert.HasCount(1, results);
        Assert.AreEqual("FPT", placesClient.LastQuery);
    }

    [TestMethod]
    public async Task SearchPlacesAsync_WithTwoCharacterQuery_CallsProviderAtMinimumLength()
    {
        var placesClient = new MapPlacesClientStub();

        await CreateService(placesClient).SearchPlacesAsync("  AB  ");

        Assert.AreEqual("AB", placesClient.LastQuery);
    }

    [TestMethod]
    public async Task SearchPlacesAsync_WithOneCharacterQuery_ReturnsEmptyBeforeProviderCall()
    {
        var placesClient = new MapPlacesClientStub();

        var results = await CreateService(placesClient).SearchPlacesAsync("  A  ");

        Assert.HasCount(0, results);
        Assert.IsNull(placesClient.LastQuery);
    }

    [TestMethod]
    public async Task GetPlaceDetailAsync_BlankReference_ThrowsArgumentException()
    {
        var service = CreateService();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetPlaceDetailAsync(" "));
    }

    [TestMethod]
    public async Task GetPlaceDetailAsync_UsesPlaceProvider()
    {
        var placesClient = new MapPlacesClientStub
        {
            Detail = new MapPlaceDetailData
            {
                Display = "FPT Shop, Hà Nội",
                Name = "FPT Shop",
                Address = "Hà Nội",
                Street = "Phố Trần Quốc Hoàn",
                Ward = "Phường Cầu Giấy",
                District = "Cầu Giấy",
                City = "Hà Nội",
                Latitude = 21.0285,
                Longitude = 105.8542
            }
        };
        var service = CreateService(placesClient);

        var result = await service.GetPlaceDetailAsync("osm:N12345");

        Assert.IsNotNull(result);
        Assert.AreEqual("osm:N12345", placesClient.LastRefId);
    }

    [TestMethod]
    public async Task GetPlaceDetailAsync_WhenProviderHasNoMatch_ReturnsNull()
    {
        var placesClient = new MapPlacesClientStub();

        var result = await CreateService(placesClient).GetPlaceDetailAsync("missing-place");

        Assert.IsNull(result);
        Assert.AreEqual("missing-place", placesClient.LastRefId);
    }

    [TestMethod]
    public async Task GetPlaceDetailAsync_WhenProviderFails_PropagatesFailure()
    {
        var failure = new InvalidOperationException("Place provider unavailable.");
        var placesClient = new MapPlacesClientStub { Failure = failure };

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            CreateService(placesClient).GetPlaceDetailAsync("valid-place"));

        Assert.AreSame(failure, exception);
        Assert.AreEqual("valid-place", placesClient.LastRefId);
    }

    [TestMethod]
    public async Task CreateCheckpointAsync_MoreThanTwoHundredMetresAway_IsRejected()
    {
        var service = CreateService();
        var request = new CreateCheckpointRequest(
            Guid.NewGuid(),
            "Community shelter",
            null,
            10.7800,
            106.7000,
            10.7700,
            106.7000,
            "low");

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateCheckpointAsync(
                Guid.NewGuid(),
                request,
                new MemoryStream(new byte[32]),
                "checkpoint.jpg",
                "image/jpeg",
                32));

        StringAssert.Contains(exception.Message, "200 metres");
    }

    private static MapService CreateService(IMapPlacesClient? placesClient = null) =>
        new(
            new MapProviderConfigurationStub(),
            placesClient ?? new MapPlacesClientStub());

    private static MapPlaceSuggestionData CreateSuggestion(string name) =>
        new()
        {
            RefId = "osm:N12345",
            Name = name,
            Address = "Hà Nội",
            Display = $"{name}, Hà Nội"
        };

    private sealed class MapProviderConfigurationStub : IMapProviderConfiguration
    {
        public MapProviderConfigurationData GetConfiguration() =>
            new()
            {
                Provider = "Mapbox",
                ApiKey = "test-key",
                SdkVersion = "3.30.0",
                StyleUrl = "mapbox://styles/mapbox/streets-v12"
            };
    }

    private sealed class MapPlacesClientStub : IMapPlacesClient
    {
        public IReadOnlyList<MapPlaceSuggestionData> Suggestions { get; init; } = [];
        public MapPlaceDetailData? Detail { get; init; }
        public Exception? Failure { get; init; }
        public string? LastQuery { get; private set; }
        public string? LastRefId { get; private set; }

        public Task<IReadOnlyList<MapPlaceSuggestionData>> SearchAsync(
            string query,
            CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            if (Failure is not null) throw Failure;
            return Task.FromResult(Suggestions);
        }

        public Task<MapPlaceDetailData?> GetDetailAsync(
            string placeId,
            CancellationToken cancellationToken = default)
        {
            LastRefId = placeId;
            if (Failure is not null) throw Failure;
            return Task.FromResult(Detail);
        }
    }
}
