using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosLocationTests
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();
    private readonly Mock<ISosRequestRepository> _repository = new();
    private readonly Mock<ISosRealtimePublisher> _publisher = new();

    private SosRequestService Service(string status = "active", bool updated = true)
    {
        _repository.Setup(r => r.GetByRequestIdAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest { SosRequestId = _id, RequesterUserId = _owner, Status = status });
        _repository.Setup(r => r.TryUpdateLocationAsync(_id, _owner, It.IsAny<Point>(),
                It.IsAny<decimal?>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(updated);
        return new SosRequestService(_repository.Object, Mock.Of<IUserRepository>(),
            Mock.Of<INotificationService>(), Mock.Of<ISafetyCircleRepository>(), realtime: _publisher.Object);
    }

    private static UpdateSosLocationRequest Sample() => new()
    {
        Latitude = 10.78, Longitude = 106.71, LocationAccuracyM = 5,
        LocationCapturedAt = DateTimeOffset.UtcNow
    };

    [TestMethod]
    [DataRow("pending")]
    [DataRow("active")]
    [DataRow("pending_confirmation")]
    public async Task OwnedActiveSos_SavesGpsAndSignalsAuthorizedMapReload(string status)
    {
        var service = Service(status);
        var sample = Sample();
        await service.UpdateLocationAsync(_owner, _id, sample);
        _repository.Verify(r => r.TryUpdateLocationAsync(_id, _owner,
            It.Is<Point>(p => p.X == 106.71 && p.Y == 10.78 && p.SRID == 4326), 5,
            sample.LocationCapturedAt!.Value.UtcDateTime, It.IsAny<CancellationToken>()), Times.Once);
        _publisher.Verify(p => p.PublishSosUpdatedAsync(_id, status, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task AnotherRequester_CannotMoveSos()
    {
        var service = Service();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => service.UpdateLocationAsync(Guid.NewGuid(), _id, Sample()));
        _repository.Verify(r => r.TryUpdateLocationAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<Point>(), It.IsAny<decimal?>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("resolved")]
    [DataRow("cancelled")]
    [DataRow("closed")]
    public async Task FinishedSos_RejectsLocation(string status)
    {
        var service = Service(status);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.UpdateLocationAsync(_owner, _id, Sample()));
        _publisher.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task OutOfOrderOrConcurrentlyClosedSample_DoesNotPublish()
    {
        var service = Service(updated: false);
        await service.UpdateLocationAsync(_owner, _id, Sample());
        _publisher.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task InvalidOrOldGps_IsRejectedBeforePersistence()
    {
        var service = Service();
        UpdateSosLocationRequest[] invalid = [
            new() { Longitude = 106, LocationCapturedAt = DateTimeOffset.UtcNow },
            new() { Latitude = double.NaN, Longitude = 106, LocationCapturedAt = DateTimeOffset.UtcNow },
            new() { Latitude = 91, Longitude = 106, LocationCapturedAt = DateTimeOffset.UtcNow },
            new() { Latitude = 10, Longitude = 181, LocationCapturedAt = DateTimeOffset.UtcNow },
            new() { Latitude = 10, Longitude = 106, LocationAccuracyM = -1, LocationCapturedAt = DateTimeOffset.UtcNow },
            new() { Latitude = 10, Longitude = 106 },
            new() { Latitude = 10, Longitude = 106, LocationCapturedAt = DateTimeOffset.UtcNow.AddMinutes(-6) },
            new() { Latitude = 10, Longitude = 106, LocationCapturedAt = DateTimeOffset.UtcNow.AddMinutes(2) }
        ];
        foreach (var sample in invalid)
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateLocationAsync(_owner, _id, sample));
        _repository.Verify(r => r.GetByRequestIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task RealtimeFailure_DoesNotFailSavedLocation()
    {
        var service = Service();
        _publisher.Setup(p => p.PublishSosUpdatedAsync(_id, "active", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("offline"));
        await service.UpdateLocationAsync(_owner, _id, Sample());
    }
}
