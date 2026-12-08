using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Mappings;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosDispatchServiceTests
{
    [TestMethod]
    [DataRow(0, 0.8, 1.0, DisplayName = "UT321_01_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    [DataRow(14, 0.8, 1.0, DisplayName = "UT321_02_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    [DataRow(15, 0.8, 3.0, DisplayName = "UT321_03_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    [DataRow(29, 0.8, 3.0, DisplayName = "UT321_04_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    [DataRow(30, 0.8, 5.0, DisplayName = "UT321_05_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    [DataRow(59, 0.8, 5.0, DisplayName = "UT321_06_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    [DataRow(60, 0.8, 10.0, DisplayName = "UT321_07_ResolveRadiusKm_ElapsedTime_SelectsConfiguredRadius")]
    public void ResolveRadiusKm_UsesConfiguredTimeline(
        int elapsedSeconds, double candidateDistanceKm, double expectedRadiusKm)
    {
        // Arrange: Chuẩn bị có người hỗ trợ gần SOS và thời gian ở các mốc mở rộng.
        // Act: Gọi ResolveRadiusKm với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng bán kính theo từng mốc.
        var radius = SosDispatchService.ResolveRadiusKm(
            TimeSpan.FromSeconds(elapsedSeconds), [candidateDistanceKm]);

        Assert.AreEqual(expectedRadiusKm, radius);
    }

    [TestMethod]
    [DataRow(0, 2.0, 3.0, DisplayName = "UT321_08_ResolveRadiusKm_EmptyInitialRadius_ExpandsImmediately")]
    [DataRow(0, 4.0, 5.0, DisplayName = "UT321_09_ResolveRadiusKm_EmptyInitialRadius_ExpandsImmediately")]
    [DataRow(0, 8.0, 10.0, DisplayName = "UT321_10_ResolveRadiusKm_EmptyInitialRadius_ExpandsImmediately")]
    public void ResolveRadiusKm_WhenCurrentRadiusIsEmpty_ExpandsImmediately(
        int elapsedSeconds, double nearestDistanceKm, double expectedRadiusKm)
    {
        // Arrange: Chuẩn bị không có người hỗ trợ trong bán kính ban đầu.
        // Act: Gọi ResolveRadiusKm với dữ liệu của từng trường hợp.
        // Assert: Xác minh mở rộng ngay đến vùng có người hỗ trợ.
        var radius = SosDispatchService.ResolveRadiusKm(
            TimeSpan.FromSeconds(elapsedSeconds), [nearestDistanceKm]);

        Assert.AreEqual(expectedRadiusKm, radius);
    }

    [TestMethod]
    [TestCategory("UT321-11")]
    public void UT321_11_ResolveRadiusKm_NoSupporter_SelectsMaximumRadius()
    {
        // Arrange: Chuẩn bị không còn ứng viên cứu hộ nào.
        // Act: Gọi ResolveRadiusKm với dữ liệu của từng trường hợp.
        // Assert: Xác minh đạt bán kính tối đa 10 km.
        var radius = SosDispatchService.ResolveRadiusKm(TimeSpan.Zero, []);

        Assert.AreEqual(10.0, radius);
    }

    [TestMethod]
    [TestCategory("UT320-01")]
    public async Task UT320_01_RequestAdditionalSupportAsync_ExistingAssignments_ExcludesBusySupporters()
    {
        // Arrange: Chuẩn bị yêu cầu tăng cường có người đã được giao và người đang bận.
        // Act: Gọi RequestAdditionalSupportAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh loại ứng viên không phù hợp và giữ thông báo ẩn danh.
        var requesterId = Guid.CreateVersion7();
        var requestingSupporterId = Guid.CreateVersion7();
        var assignedSupporterId = Guid.CreateVersion7();
        var availableSupporterId = Guid.CreateVersion7();
        var busySupporterId = Guid.CreateVersion7();
        var dispatcherId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var notifications = new Mock<INotificationRepository>();
        var recipients = new Mock<IGenericRepository<NotificationRecipient>>();
        var users = new Mock<IUserRepository>();
        var staff = new Mock<IStaffRepository>();
        var rescues = new Mock<IRescueRepository>();
        var realtime = new Mock<INotificationRealtimePublisher>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        Notification? saved = null;
        NotificationResponse? deliveredToSupporter = null;
        notifications.Setup(repository => repository.ExistsAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<Notification, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        notifications.Setup(repository => repository.AddAsync(
                It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((notification, _) => saved = notification)
            .Returns(Task.CompletedTask);
        notifications.Setup(repository => repository.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        users.Setup(repository => repository.GetUsersAsync(
                "Supporter", "active", null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                NewSupporter(requestingSupporterId, now),
                NewSupporter(assignedSupporterId, now),
                NewSupporter(busySupporterId, now),
                NewSupporter(availableSupporterId, now)
            ]);
        staff.Setup(repository => repository.GetStaffsAsync(
                "Dispatcher", "active", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new Staff
            {
                StaffId = dispatcherId,
                Position = "Dispatcher",
                Status = "active",
                FullName = "Dispatcher A",
                Email = "dispatcher@example.test",
                StaffCode = "D001"
            }]);
        rescues.Setup(repository => repository.GetActiveBySosAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new RescueRequest { SupporterUserId = requestingSupporterId },
                new RescueRequest { SupporterUserId = assignedSupporterId }
            ]);
        rescues.Setup(repository => repository.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid> { busySupporterId });
        realtime.Setup(publisher => publisher.PublishToUserAsync(
                availableSupporterId,
                It.IsAny<NotificationResponse>(),
                It.IsAny<CancellationToken>()))
            .Callback<Guid, NotificationResponse, CancellationToken>(
                (_, response, _) => deliveredToSupporter = response)
            .Returns(Task.CompletedTask);
        var service = new SosDispatchService(
            notifications.Object,
            recipients.Object,
            users.Object,
            staff.Object,
            Mock.Of<ISafetyCircleRepository>(),
            rescues.Object,
            OnlinePresence(),
            realtime.Object,
            TimeProvider.System,
            Mock.Of<ILogger<SosDispatchService>>(),
            additionalRequests.Object);
        var request = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            DangerLevel = "high",
            Status = "active",
            Location = new Point(106.7, 10.77) { SRID = 4326 },
            TriggeredAt = now.AddMinutes(-5)
        };

        var additionalRequest = new AdditionalRescueRequest
        {
            AdditionalRescueRequestId = Guid.CreateVersion7(),
            SosRequestId = sosId,
            RequestingRescueRequestId = Guid.CreateVersion7(),
            RequestingSupporterUserId = requestingSupporterId,
            Reason = "Need help moving the Customer",
            RequestedSupporterCount = 2,
            Status = "active",
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(15)
        };
        var result = await service.RequestAdditionalSupportAsync(request, additionalRequest);

        Assert.AreEqual(1, result.SupporterRecipientCount);
        Assert.AreEqual(1, result.DispatcherRecipientCount);
        Assert.IsNotNull(saved);
        Assert.AreEqual(NotificationConstants.AdditionalRescueSupportType, saved.NotificationType);
        Assert.AreEqual(sosId, saved.TargetId);
        Assert.IsFalse(saved.Content.Contains("name", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(saved.Content.Contains("phone", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(saved.NotificationRecipients.Any(item =>
            item.AppUserId == availableSupporterId));
        Assert.IsFalse(saved.NotificationRecipients.Any(item =>
            item.AppUserId == requestingSupporterId ||
            item.AppUserId == assignedSupporterId ||
            item.AppUserId == busySupporterId));
        Assert.IsTrue(saved.NotificationRecipients.Any(item => item.StaffId == dispatcherId));
        additionalRequests.Verify(repository => repository.AddAsync(
            additionalRequest, It.IsAny<CancellationToken>()), Times.Once);
        saved.CreatedByAppUser = new AppUser
        {
            AppUserId = requestingSupporterId,
            FullName = "Must stay hidden",
            UserType = "Supporter"
        };
        var storedNotificationResponse = saved.ToQueuedResponse();
        Assert.AreEqual("Community SOS", storedNotificationResponse.SenderName);
        Assert.AreEqual("System", storedNotificationResponse.SenderRole);
        Assert.IsNotNull(deliveredToSupporter);
        Assert.AreEqual("Community SOS", deliveredToSupporter.SenderName);
        Assert.AreEqual("System", deliveredToSupporter.SenderRole);
        realtime.Verify(publisher => publisher.PublishToUserAsync(
            availableSupporterId, It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(),
            It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(publisher => publisher.PublishToStaffAsync(
            dispatcherId, It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT319-01")]
    public async Task UT319_01_DispatchAsync_BusySupporter_ExcludesRecipient()
    {
        // Arrange: Chuẩn bị có người hỗ trợ rảnh và người đang bận.
        // Act: Gọi DispatchAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ gửi cho người rảnh.
        var requesterId = Guid.CreateVersion7();
        var busySupporterId = Guid.CreateVersion7();
        var availableSupporterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var notifications = new Mock<INotificationRepository>();
        var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>();
        Notification? saved = null;
        notifications.Setup(repository => repository.ExistsAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<Notification, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        notifications.Setup(repository => repository.AddAsync(
                It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((notification, _) => saved = notification)
            .Returns(Task.CompletedTask);
        notifications.Setup(repository => repository.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        users.Setup(repository => repository.GetUsersAsync(
                "Supporter", "active", null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                NewSupporter(busySupporterId, now),
                NewSupporter(availableSupporterId, now)
            ]);
        rescues.Setup(repository => repository.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid> { busySupporterId });
        var service = new SosDispatchService(
            notifications.Object,
            Mock.Of<IGenericRepository<NotificationRecipient>>(),
            users.Object,
            Mock.Of<IStaffRepository>(),
            Mock.Of<ISafetyCircleRepository>(),
            rescues.Object,
            OnlinePresence(),
            Mock.Of<INotificationRealtimePublisher>(),
            TimeProvider.System,
            Mock.Of<ILogger<SosDispatchService>>());
        var request = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            DangerLevel = "high",
            Status = "pending",
            Location = new Point(106.7, 10.77) { SRID = 4326 },
            TriggeredAt = now
        };

        await service.DispatchAsync(request, true, false);

        Assert.IsNotNull(saved);
        Assert.IsFalse(saved.NotificationRecipients.Any(item => item.AppUserId == busySupporterId));
        Assert.IsTrue(saved.NotificationRecipients.Any(item => item.AppUserId == availableSupporterId));
    }

    [TestMethod]
    [TestCategory("UT319-02")]
    public async Task UT319_02_DispatchAsync_OfflineSupporter_SkipsNotificationAndAssignment()
    {
        // Arrange: Chuẩn bị người hỗ trợ không trực tuyến.
        // Act: Gọi DispatchAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không gửi thông báo hay sửa nhiệm vụ.
        var requesterId = Guid.CreateVersion7();
        var supporterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var notifications = new Mock<INotificationRepository>();
        var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>();
        var presence = new Mock<ISupporterPresenceService>();
        notifications.Setup(item => item.ExistsAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<Notification, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        users.Setup(item => item.GetUsersAsync(
                "Supporter", "active", null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([NewSupporter(supporterId, now)]);
        rescues.Setup(item => item.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        presence.Setup(item => item.GetStatusesAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, SupporterPresenceStatus>
            {
                [supporterId] = new(supporterId, false, null)
            });
        var service = new SosDispatchService(
            notifications.Object,
            Mock.Of<IGenericRepository<NotificationRecipient>>(),
            users.Object,
            Mock.Of<IStaffRepository>(),
            Mock.Of<ISafetyCircleRepository>(),
            rescues.Object,
            presence.Object,
            Mock.Of<INotificationRealtimePublisher>(),
            TimeProvider.System,
            Mock.Of<ILogger<SosDispatchService>>());
        var request = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            DangerLevel = "high",
            Status = "pending",
            Location = new Point(106.7, 10.77) { SRID = 4326 },
            TriggeredAt = now
        };

        await service.DispatchAsync(request, true, false);

        notifications.Verify(item => item.AddAsync(
            It.IsAny<Notification>(), It.IsAny<CancellationToken>()), Times.Never);
        rescues.Verify(item => item.Update(It.IsAny<RescueRequest>()), Times.Never);
        rescues.Verify(item => item.Delete(It.IsAny<RescueRequest>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT319-03")]
    public async Task UT319_03_DispatchAsync_BackgroundAvailableSupporter_PushesAfterSave()
    {
        // Arrange: Chuẩn bị người đủ điều kiện đang chạy ứng dụng nền.
        // Act: Gọi DispatchAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu rồi mới gửi thông báo push.
        var supporterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var notifications = new Mock<INotificationRepository>();
        var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>();
        var presence = new Mock<ISupporterPresenceService>();
        var push = new Mock<INotificationPushSender>();
        var saved = false;
        notifications.Setup(item => item.GetUsersWithActivePushTokensAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([supporterId]);
        notifications.Setup(item => item.GetActivePushTokensAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(["registered-token"]);
        notifications.Setup(item => item.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => saved = true).ReturnsAsync(1);
        users.Setup(item => item.GetUsersAsync(
                "Supporter", "active", null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([NewSupporter(supporterId, now)]);
        rescues.Setup(item => item.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        presence.Setup(item => item.GetStatusesAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, SupporterPresenceStatus>
            {
                [supporterId] = new(supporterId, false, null)
            });
        push.Setup(item => item.SendEmergencyAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<Guid>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<CancellationToken>(),
                It.IsAny<string?>(), It.IsAny<Guid?>()))
            .Callback(() => Assert.IsTrue(saved))
            .ReturnsAsync(new PushSendResult(1, 0, null));
        var service = new SosDispatchService(
            notifications.Object, Mock.Of<IGenericRepository<NotificationRecipient>>(),
            users.Object, Mock.Of<IStaffRepository>(), Mock.Of<ISafetyCircleRepository>(),
            rescues.Object, presence.Object, Mock.Of<INotificationRealtimePublisher>(),
            TimeProvider.System, Mock.Of<ILogger<SosDispatchService>>(), pushSender: push.Object);
        var request = new SosRequest
        {
            SosRequestId = sosId, RequesterUserId = Guid.CreateVersion7(),
            DangerLevel = "high", Status = "pending",
            Location = new Point(106.7, 10.77) { SRID = 4326 }, TriggeredAt = now
        };

        await service.DispatchAsync(request, true, false);

        push.Verify(item => item.SendEmergencyAsync(
            It.Is<IReadOnlyCollection<string>>(tokens => tokens.Contains("registered-token")),
            sosId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<DateTime>(), NotificationConstants.SosAlertType,
            It.IsAny<CancellationToken>(), NotificationConstants.SosRequestTarget, sosId), Times.Once);
    }

    private static ISupporterPresenceService OnlinePresence()
    {
        var service = new Mock<ISupporterPresenceService>();
        service.Setup(item => item.GetStatusesAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) =>
                ids.ToDictionary(
                    id => id,
                    id => new SupporterPresenceStatus(id, true, DateTimeOffset.UtcNow)));
        return service.Object;
    }

    private static AppUser NewSupporter(Guid id, DateTime capturedAt) => new()
    {
        AppUserId = id,
        UserType = "Supporter",
        Status = "active",
        SupporterStatus = "active",
        CredibilityScore = 100,
        IsAvailableForSupport = true,
        SupportLocation = new Point(106.705, 10.775) { SRID = 4326 },
        SupportLocationCapturedAt = capturedAt,
        FullName = "Supporter",
        Email = $"{id}@example.test",
        ConnectionCode = id.ToString("N")
    };
}
