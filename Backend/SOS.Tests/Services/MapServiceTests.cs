using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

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

    [TestMethod]
    public async Task GetDangerZonesAsync_PublicView_ExcludesUnapprovedZones()
    {
        var repository = new DangerZoneRepositoryStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository);

        await service.GetDangerZonesAsync();

        Assert.IsFalse(repository.LastIncludeUnapproved);
    }

    [TestMethod]
    public async Task CreateDangerZoneAsync_OpenBoundary_IsClosedAndDefaultsToPending()
    {
        var repository = new DangerZoneRepositoryStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository);

        var result = await service.CreateDangerZoneAsync(
            Guid.NewGuid(),
            new CreateDangerZoneRequest(
                "Flood area",
                "Frequently flooded road",
                [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                "high"),
            null,
            null,
            null,
            0);

        Assert.AreEqual("pending", result.Status);
        Assert.HasCount(4, result.Boundary);
        Assert.AreEqual(result.Boundary[0], result.Boundary[^1]);
    }

    [TestMethod]
    public async Task CreateDangerZoneAsync_WithImage_UploadsUsingZoneId()
    {
        var repository = new DangerZoneRepositoryStub();
        var images = new DangerZoneImageStorageStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository,
            dangerZoneImageStorage: images);

        var result = await service.CreateDangerZoneAsync(
            Guid.NewGuid(),
            new CreateDangerZoneRequest(
                "Flood area",
                null,
                [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                "high"),
            new MemoryStream(new byte[32]),
            "zone.jpg",
            "image/jpeg",
            32);

        Assert.AreEqual(result.ZoneId, images.UploadedZoneId);
        Assert.AreEqual($"/map/danger-zones/{result.ZoneId}/image", result.ImageUrl);
    }

    [TestMethod]
    public async Task CreateDangerZoneAsync_PublishesRealtimeChangeAfterPersistence()
    {
        var repository = new DangerZoneRepositoryStub();
        var realtime = new DangerZoneRealtimePublisherStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository,
            dangerZoneRealtimePublisher: realtime);

        var result = await service.CreateDangerZoneAsync(
            Guid.NewGuid(),
            new CreateDangerZoneRequest(
                "Flood area",
                null,
                [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                "high",
                "approved"),
            null,
            null,
            null,
            0);

        Assert.AreSame(result, realtime.LastChanged);
        Assert.IsFalse(realtime.LastWasPublic);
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

    private sealed class DangerZoneRepositoryStub : IDangerZoneRepository
    {
        public bool LastIncludeUnapproved { get; private set; }

        public Task<IReadOnlyList<DangerZoneData>> GetVisibleAsync(
            bool includeUnapproved,
            CancellationToken cancellationToken = default)
        {
            LastIncludeUnapproved = includeUnapproved;
            return Task.FromResult<IReadOnlyList<DangerZoneData>>([]);
        }

        public Task<DangerZoneData?> GetDetailAsync(
            Guid zoneId,
            bool includeUnapproved,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<DangerZoneData?>(null);

        public Task<DangerZoneData> CreateAsync(
            SaveDangerZoneData zone,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new DangerZoneData(
                zone.ZoneId,
                zone.ZoneName,
                zone.Description,
                zone.Boundary,
                zone.RiskLevel,
                zone.Status,
                zone.CreatedByStaffId,
                "Map moderator",
                zone.UpdatedAt,
                zone.UpdatedAt));

        public Task<DangerZoneData?> UpdateAsync(
            SaveDangerZoneData zone,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<DangerZoneData?>(null);

        public Task<bool> DeleteAsync(
            Guid zoneId,
            CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class DangerZoneImageStorageStub : IDangerZoneImageStorage
    {
        public Guid? UploadedZoneId { get; private set; }

        public Task UploadAsync(
            Guid zoneId,
            Stream content,
            string fileName,
            string? contentType,
            long fileSizeBytes,
            CancellationToken cancellationToken = default)
        {
            UploadedZoneId = zoneId;
            return Task.CompletedTask;
        }

        public Task<EvidenceFileContent?> DownloadAsync(
            Guid zoneId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<EvidenceFileContent?>(null);

        public Task DeleteAsync(Guid zoneId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class DangerZoneRealtimePublisherStub : IDangerZoneRealtimePublisher
    {
        public DangerZoneResponse? LastChanged { get; private set; }
        public bool LastWasPublic { get; private set; }

        public Task PublishChangedAsync(
            DangerZoneResponse zone,
            bool wasPublic,
            CancellationToken cancellationToken = default)
        {
            LastChanged = zone;
            LastWasPublic = wasPublic;
            return Task.CompletedTask;
        }

        public Task PublishDeletedAsync(
            Guid zoneId,
            bool wasPublic,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
