using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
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
    [TestCategory("UT038-02")]
    public async Task SearchPlacesAsync_BlankQuery_DoesNotCallProvider()
    {
        var placesClient = new MapPlacesClientStub();
        var service = CreateService(placesClient);

        var results = await service.SearchPlacesAsync(" ");

        Assert.HasCount(0, results);
        Assert.IsNull(placesClient.LastQuery);
    }

    [TestMethod]
    [TestCategory("UT038-01")]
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
    [TestCategory("UT038-03")]
    public async Task SearchPlacesAsync_WithTwoCharacterQuery_CallsProviderAtMinimumLength()
    {
        var placesClient = new MapPlacesClientStub();

        await CreateService(placesClient).SearchPlacesAsync("  AB  ");

        Assert.AreEqual("AB", placesClient.LastQuery);
    }

    [TestMethod]
    [TestCategory("UT038-04")]
    public async Task SearchPlacesAsync_WithOneCharacterQuery_ReturnsEmptyBeforeProviderCall()
    {
        var placesClient = new MapPlacesClientStub();

        var results = await CreateService(placesClient).SearchPlacesAsync("  A  ");

        Assert.HasCount(0, results);
        Assert.IsNull(placesClient.LastQuery);
    }

    [TestMethod]
    [TestCategory("UT039-02")]
    public async Task GetPlaceDetailAsync_BlankReference_ThrowsArgumentException()
    {
        var service = CreateService();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetPlaceDetailAsync(" "));
    }

    [TestMethod]
    [TestCategory("UT039-01")]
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
    [TestCategory("UT039-03")]
    public async Task GetPlaceDetailAsync_WhenProviderHasNoMatch_ReturnsNull()
    {
        var placesClient = new MapPlacesClientStub();

        var result = await CreateService(placesClient).GetPlaceDetailAsync("missing-place");

        Assert.IsNull(result);
        Assert.AreEqual("missing-place", placesClient.LastRefId);
    }

    [TestMethod]
    [TestCategory("UT039-04")]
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
    public async Task ReverseGeocodeAsync_ValidatesAndUsesPlaceProvider()
    {
        var placesClient = new MapPlacesClientStub
        {
            Detail = new MapPlaceDetailData
            {
                Display = "Can Tho, Vietnam",
                Name = "Can Tho",
                Address = "Can Tho, Vietnam",
                Street = string.Empty,
                Ward = string.Empty,
                District = "Ninh Kieu",
                City = "Can Tho",
                Latitude = 10.03,
                Longitude = 105.78
            }
        };

        var result = await CreateService(placesClient).ReverseGeocodeAsync(10.03, 105.78);

        Assert.IsNotNull(result);
        Assert.AreEqual((10.03, 105.78), placesClient.LastReverseLocation);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            CreateService(placesClient).ReverseGeocodeAsync(91, 105.78));
    }

    [TestMethod]
    public async Task GetDirectionsAsync_MapsRouteGeometryStepsAndEta()
    {
        var directions = new MapDirectionsClientStub
        {
            Route = new MapDirectionData(
                [new(10.0, 106.0), new(10.1, 106.1)],
                1500,
                600,
                [new(
                    "Turn right",
                    "turn",
                    "right",
                    "Example road",
                    new(10.05, 106.05),
                    500,
                    120)])
        };
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            mapDirectionsClient: directions);

        var result = await service.GetDirectionsAsync(
            new MapDirectionsRequest(10.0, 106.0, 10.1, 106.1));

        Assert.IsNotNull(result);
        Assert.AreEqual("driving", result.Profile);
        Assert.AreEqual(1500, result.DistanceMeters);
        Assert.AreEqual(600, result.DurationSeconds);
        Assert.HasCount(2, result.Geometry.Coordinates);
        Assert.AreEqual(106.0, result.Geometry.Coordinates[0][0]);
        Assert.AreEqual(10.0, result.Geometry.Coordinates[0][1]);
        Assert.HasCount(1, result.Steps);
        Assert.AreEqual("Turn right", result.Steps[0].Instruction);
        Assert.AreEqual("driving", directions.LastProfile);
    }

    [TestMethod]
    public async Task GetDirectionsAsync_RejectsUnsupportedProfileBeforeProviderCall()
    {
        var directions = new MapDirectionsClientStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            mapDirectionsClient: directions);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetDirectionsAsync(
                new MapDirectionsRequest(10.0, 106.0, 10.1, 106.1, "walking")));

        Assert.IsNull(directions.LastProfile);
    }

    [TestMethod]
    public async Task GetSafeDirectionsAsync_ReturnsRouteWithRiskAssessment()
    {
        var directions = new MapDirectionsClientStub
        {
            Route = new MapDirectionData(
                [new(10.0, 106.0), new(10.1, 106.1)],
                1500,
                600,
                [])
        };
        var recommendation = new SafeRouteRecommendationServiceStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            mapDirectionsClient: directions,
            safeRouteRecommendationService: recommendation);

        var result = await service.GetSafeDirectionsAsync(
            new MapDirectionsRequest(10.0, 106.0, 10.1, 106.1));

        Assert.IsNotNull(result);
        Assert.AreEqual("route-1", result.RecommendedRouteId);
        Assert.HasCount(1, result.Routes);
        Assert.AreEqual(1500, result.Routes[0].Route.DistanceMeters);
        Assert.AreEqual(25, result.Routes[0].RiskAssessment.RiskScore);
        Assert.AreSame(directions.Route, recommendation.LastRoutes?[0]);
    }

    [TestMethod]
    [TestCategory("UT040-03")]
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

    // UT155-C01: the community detail read uses the approved-only repository query.
    [TestMethod]
    [TestCategory("UT155-C01")]
    public async Task GetDangerZoneAsync_CommunityDetail_RequestsApprovedDataOnly()
    {
        var zoneId = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();
        var repository = new Mock<IDangerZoneRepository>(MockBehavior.Strict);
        repository.Setup(value => value.GetDetailAsync(zoneId, false, cancellation.Token))
            .ReturnsAsync((DangerZoneData?)null);
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository.Object);

        var detail = await service.GetDangerZoneAsync(zoneId, cancellationToken: cancellation.Token);

        Assert.IsNull(detail);
        repository.Verify(value => value.GetDetailAsync(zoneId, false, cancellation.Token), Times.Once);
    }

    [TestMethod]
    public async Task CreateDangerZoneAsync_WithoutExpiration_CreatesIndefinitePendingZone()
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
                "Frequently flooded road",
                [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                "high"),
            new MemoryStream(new byte[32]),
            "zone.jpg",
            "image/jpeg",
            32);

        Assert.AreEqual("pending", result.Status);
        Assert.HasCount(4, result.Boundary);
        Assert.AreEqual(result.Boundary[0], result.Boundary[^1]);
        Assert.IsNull(result.ExpiresAt);
    }

    [TestMethod]
    public async Task CreateDangerZoneAsync_FutureExpiration_IsReturned()
    {
        var repository = new DangerZoneRepositoryStub();
        var images = new DangerZoneImageStorageStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository,
            dangerZoneImageStorage: images);
        var expiresAt = DateTime.UtcNow.AddHours(6);

        var result = await service.CreateDangerZoneAsync(
            Guid.NewGuid(),
            new CreateDangerZoneRequest(
                "Flood area", null,
                [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                "high", "approved", expiresAt),
            new MemoryStream(new byte[32]), "zone.jpg", "image/jpeg", 32);

        Assert.AreEqual(expiresAt, result.ExpiresAt);
        Assert.AreEqual(
            result.CreatedAt.AddTicks((expiresAt - result.CreatedAt).Ticks / 2),
            result.VerificationEligibleAt);
    }

    [TestMethod]
    public async Task UpdateDangerZoneAsync_PastExpiration_IsRejected()
    {
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: new DangerZoneRepositoryStub());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.UpdateDangerZoneAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new UpdateDangerZoneRequest(
                    "Flood area", null,
                    [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                    "high", "approved", DateTime.UtcNow.AddMinutes(-1)),
                null, null, null, 0));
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
        var images = new DangerZoneImageStorageStub();
        var realtime = new DangerZoneRealtimePublisherStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository,
            dangerZoneImageStorage: images,
            dangerZoneRealtimePublisher: realtime);

        var result = await service.CreateDangerZoneAsync(
            Guid.NewGuid(),
            new CreateDangerZoneRequest(
                "Flood area",
                null,
                [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                "high",
                "approved"),
            new MemoryStream(new byte[32]),
            "zone.jpg",
            "image/jpeg",
            32);

        Assert.AreSame(result, realtime.LastChanged);
        Assert.IsFalse(realtime.LastWasPublic);
    }

    [TestMethod]
    public async Task CreateDangerZoneAsync_WithoutImage_IsRejectedBeforePersistence()
    {
        var repository = new DangerZoneRepositoryStub();
        var service = new MapService(
            new MapProviderConfigurationStub(),
            new MapPlacesClientStub(),
            dangerZoneRepository: repository);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateDangerZoneAsync(
                Guid.NewGuid(),
                new CreateDangerZoneRequest(
                    "Flood area", null,
                    [new(10.0, 106.0), new(10.0, 106.1), new(10.1, 106.0)],
                    "high"),
                null, null, null, 0));

        StringAssert.Contains(exception.Message, "danger zone image");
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
        public (double Latitude, double Longitude)? LastReverseLocation { get; private set; }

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

        public Task<MapPlaceDetailData?> ReverseGeocodeAsync(
            double latitude,
            double longitude,
            CancellationToken cancellationToken = default)
        {
            LastReverseLocation = (latitude, longitude);
            if (Failure is not null) throw Failure;
            return Task.FromResult(Detail);
        }
    }

    private sealed class MapDirectionsClientStub : IMapDirectionsClient
    {
        public MapDirectionData? Route { get; init; }
        public string? LastProfile { get; private set; }

        public Task<MapDirectionData?> GetRouteAsync(
            double originLatitude,
            double originLongitude,
            double destinationLatitude,
            double destinationLongitude,
            string profile,
            CancellationToken cancellationToken = default)
        {
            LastProfile = profile;
            return Task.FromResult(Route);
        }

        public Task<IReadOnlyList<MapDirectionData>> GetRoutesAsync(
            double originLatitude,
            double originLongitude,
            double destinationLatitude,
            double destinationLongitude,
            string profile,
            CancellationToken cancellationToken = default)
        {
            LastProfile = profile;
            return Task.FromResult<IReadOnlyList<MapDirectionData>>(
                Route is null ? [] : [Route]);
        }
    }

    private sealed class SafeRouteRecommendationServiceStub : ISafeRouteRecommendationService
    {
        public IReadOnlyList<MapDirectionData>? LastRoutes { get; private set; }

        public Task<SafeRouteRecommendation> RecommendAsync(
            IReadOnlyList<MapDirectionData> routes,
            CancellationToken cancellationToken = default)
        {
            LastRoutes = routes;
            var risk = new RouteRiskAssessmentResponse(
                25, "medium", "rule-v1", DateTimeOffset.UtcNow, []);
            return Task.FromResult(new SafeRouteRecommendation(
                "route-1",
                "One route was available.",
                [new SafeRouteCandidate("route-1", routes[0], risk, true, 0, 0)]));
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
                zone.UpdatedAt,
                zone.ExpiresAt));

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
