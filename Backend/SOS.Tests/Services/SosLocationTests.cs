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
    [DataRow("pending", DisplayName = "UT327_01_UpdateLocationAsync_OwnerWithEligibleStatus_SavesAndPublishes")]
    [DataRow("active", DisplayName = "UT327_02_UpdateLocationAsync_OwnerWithEligibleStatus_SavesAndPublishes")]
    [DataRow("pending_confirmation", DisplayName = "UT327_03_UpdateLocationAsync_OwnerWithEligibleStatus_SavesAndPublishes")]
    public async Task OwnedActiveSos_SavesGpsAndSignalsAuthorizedMapReload(string status)
    {
        // Arrange: Chuẩn bị chủ SOS gửi tọa độ với trạng thái đang theo dõi.
        // Act: Gọi UpdateLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu đúng tọa độ và gửi một sự kiện cập nhật.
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
    [TestCategory("UT327-04")]
    public async Task UT327_04_UpdateLocationAsync_ForeignActor_RejectsLocationUpdate()
    {
        // Arrange: Chuẩn bị người khác gửi cập nhật vị trí.
        // Act: Gọi UpdateLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối và không ghi tọa độ.
        var service = Service();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => service.UpdateLocationAsync(Guid.NewGuid(), _id, Sample()));
        _repository.Verify(r => r.TryUpdateLocationAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<Point>(), It.IsAny<decimal?>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("resolved", DisplayName = "UT327_05_UpdateLocationAsync_ClosedStatus_RejectsLocation")]
    [DataRow("cancelled", DisplayName = "UT327_06_UpdateLocationAsync_ClosedStatus_RejectsLocation")]
    [DataRow("closed", DisplayName = "UT327_07_UpdateLocationAsync_ClosedStatus_RejectsLocation")]
    public async Task FinishedSos_RejectsLocation(string status)
    {
        // Arrange: Chuẩn bị SOS đã giải quyết, hủy hoặc đóng.
        // Act: Gọi UpdateLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không đổi vị trí hoặc gửi sự kiện.
        var service = Service(status);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.UpdateLocationAsync(_owner, _id, Sample()));
        _publisher.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT327-08")]
    public async Task UT327_08_UpdateLocationAsync_StaleWrite_SkipsRealtimeUpdate()
    {
        // Arrange: Chuẩn bị mẫu đến muộn hoặc SOS bị đóng đồng thời.
        // Act: Gọi UpdateLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không gửi sự kiện khi không có cập nhật được lưu.
        var service = Service(updated: false);
        await service.UpdateLocationAsync(_owner, _id, Sample());
        _publisher.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT327-09")]
    public async Task UT327_09_UpdateLocationAsync_InvalidOrOldSample_RejectsBeforeLookup()
    {
        // Arrange: Chuẩn bị tọa độ, độ chính xác hoặc thời điểm không hợp lệ.
        // Act: Gọi UpdateLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối mẫu trước khi tra cứu.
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
    [TestCategory("UT327-10")]
    public async Task UT327_10_UpdateLocationAsync_RealtimeFailure_ReturnsAfterSave()
    {
        // Arrange: Chuẩn bị gửi sự kiện thời gian thực thất bại sau khi lưu.
        // Act: Gọi UpdateLocationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không trả lỗi cập nhật vị trí.
        var service = Service();
        _publisher.Setup(p => p.PublishSosUpdatedAsync(_id, "active", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("offline"));
        await service.UpdateLocationAsync(_owner, _id, Sample());
    }
}
