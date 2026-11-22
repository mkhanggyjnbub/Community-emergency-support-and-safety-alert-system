using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class DispatcherRescueServiceTests
{
    [TestMethod]
    public async Task GetAdditionalRequestsAsync_ReturnsNewestRequestsWithDispatcherContext()
    {
        var sosId = Guid.CreateVersion7();
        var supporterId = Guid.CreateVersion7();
        var sosRequests = new Mock<ISosRequestRepository>();
        sosRequests.Setup(repository => repository.GetAdditionalRescueRequestsAsync(
                100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new AdditionalRescueRequest
                {
                    AdditionalRescueRequestId = Guid.CreateVersion7(),
                    SosRequestId = sosId,
                    RequestingRescueRequestId = Guid.CreateVersion7(),
                    RequestingSupporterUserId = supporterId,
                    RequestingSupporterUser = NewSupporter(supporterId, true),
                    SosRequest = NewSos(sosId),
                    Reason = "Need help carrying the Customer",
                    RequestedSupporterCount = 2,
                    AcceptedSupporterCount = 1,
                    Status = "active",
                    CreatedAt = DateTime.UtcNow.AddMinutes(-2),
                    ExpiresAt = DateTime.UtcNow.AddMinutes(8)
                }
            });
        var service = new DispatcherRescueService(
            sosRequests.Object,
            Mock.Of<IUserRepository>(),
            Mock.Of<IRescueRepository>(),
            Mock.Of<INotificationRepository>(),
            Mock.Of<IGenericRepository<NotificationRecipient>>(),
            OnlinePresence(),
            Mock.Of<INotificationRealtimePublisher>(),
            TimeProvider.System,
            Mock.Of<ILogger<DispatcherRescueService>>());

        var result = await service.GetAdditionalRequestsAsync();

        Assert.HasCount(1, result);
        Assert.AreEqual(sosId, result[0].SosRequestId);
        Assert.AreEqual("Ready Supporter", result[0].RequestingSupporterName);
        Assert.AreEqual("high", result[0].DangerLevel);
        Assert.AreEqual(1, result[0].AcceptedSupporterCount);
    }

    [TestMethod]
    public async Task ReinforcementWithTwoPlacesCanInviteFivePeopleWithoutAssigningThem()
    {
        var sosId = Guid.NewGuid(); var additionalId = Guid.NewGuid();
        var sos = new Mock<ISosRequestRepository>(); var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>(); var notifications = new Mock<INotificationRepository>();
        var recipients = new Mock<IGenericRepository<NotificationRecipient>>();
        var additional = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        sos.Setup(r => r.GetByRequestIdAsync(sosId, It.IsAny<CancellationToken>())).ReturnsAsync(NewSos(sosId));
        users.Setup(r => r.GetByIdAsync(It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((object[] keys, CancellationToken _) => NewSupporter((Guid)keys[0], true));
        rescues.Setup(r => r.GetActiveBySosAsync(sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RescueRequest { SupporterUserId = Guid.NewGuid(), Status = "accepted" }]);
        rescues.Setup(r => r.GetBusySupporterIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new HashSet<Guid>());
        var request = new AdditionalRescueRequest { AdditionalRescueRequestId = additionalId, SosRequestId = sosId,
            Status = "active", RequestedSupporterCount = 2, ExpiresAt = DateTime.UtcNow.AddMinutes(10) };
        additional.Setup(r => r.FirstOrDefaultAsync(It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(), It.IsAny<CancellationToken>())).ReturnsAsync(request);
        notifications.Setup(r => r.GetAppUserRecipientIdsAsync(additionalId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        notifications.Setup(r => r.GetByIdAsync(It.IsAny<object[]>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Notification {
            NotificationId = additionalId, NotificationType = NotificationConstants.AdditionalRescueSupportType,
            Title = "Reinforcement", Content = "Need two people", TargetId = sosId });
        var service = new DispatcherRescueService(sos.Object, users.Object, rescues.Object, notifications.Object,
            recipients.Object, OnlinePresence(), Mock.Of<INotificationRealtimePublisher>(), TimeProvider.System,
            Mock.Of<ILogger<DispatcherRescueService>>(), additional.Object);
        for (var i = 0; i < 5; i++) await service.InviteSupporterAsync(Guid.NewGuid(), sosId, Guid.NewGuid());
        recipients.Verify(r => r.AddAsync(It.Is<NotificationRecipient>(n => n.NotificationId == additionalId), It.IsAny<CancellationToken>()), Times.Exactly(5));
        Assert.AreEqual(0, request.AcceptedSupporterCount);
        rescues.Verify(r => r.AddAsync(It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSupportersAsync_ReturnsReadyAndNotReadySupporters()
    {
        var sosId = Guid.CreateVersion7();
        var readyId = Guid.CreateVersion7();
        var notReadyId = Guid.CreateVersion7();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>();
        var notifications = new Mock<INotificationRepository>();
        sosRequests.Setup(repository => repository.GetByRequestIdAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewSos(sosId));
        users.Setup(repository => repository.GetUsersAsync(
                "Supporter", null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                NewSupporter(readyId, true),
                NewSupporter(notReadyId, false)
            ]);
        rescues.Setup(repository => repository.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        rescues.Setup(repository => repository.GetActiveBySosAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        notifications.Setup(repository => repository.GetAppUserRecipientIdsAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var service = CreateService(
            sosRequests.Object, users.Object, rescues.Object, notifications.Object);

        var result = await service.GetSupportersAsync(sosId);

        Assert.AreEqual(2, result.Count);
        Assert.AreEqual(readyId, result[0].SupporterUserId);
        Assert.IsTrue(result[0].CanInvite);
        Assert.AreEqual("https://example.test/supporter.jpg", result[0].AvatarUrl);
        Assert.AreEqual("Can Tho - Ninh Kieu", result[0].Address);
        Assert.AreEqual("92", result[0].ProvinceCode);
        var notReady = result.Single(item => item.SupporterUserId == notReadyId);
        Assert.IsFalse(notReady.IsReadyToHelp);
        Assert.IsFalse(notReady.CanInvite);
        Assert.AreEqual("Not Ready to help", notReady.UnavailableReason);
    }

    [TestMethod]
    public async Task GetSupportersAsync_OfflineSupporterCannotBeInvited()
    {
        var sosId = Guid.CreateVersion7();
        var supporterId = Guid.CreateVersion7();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>();
        var notifications = new Mock<INotificationRepository>();
        var presence = new Mock<ISupporterPresenceService>();
        sosRequests.Setup(item => item.GetByRequestIdAsync(sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewSos(sosId));
        users.Setup(item => item.GetUsersAsync(
                "Supporter", null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([NewSupporter(supporterId, true)]);
        rescues.Setup(item => item.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        rescues.Setup(item => item.GetActiveBySosAsync(sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        notifications.Setup(item => item.GetAppUserRecipientIdsAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        presence.Setup(item => item.GetStatusesAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, SupporterPresenceStatus>
            {
                [supporterId] = new(supporterId, false, null)
            });
        var service = new DispatcherRescueService(
            sosRequests.Object,
            users.Object,
            rescues.Object,
            notifications.Object,
            Mock.Of<IGenericRepository<NotificationRecipient>>(),
            presence.Object,
            Mock.Of<INotificationRealtimePublisher>(),
            TimeProvider.System,
            Mock.Of<ILogger<DispatcherRescueService>>());

        var result = await service.GetSupportersAsync(sosId);

        Assert.HasCount(1, result);
        Assert.IsFalse(result[0].IsOnline);
        Assert.IsFalse(result[0].CanInvite);
        Assert.AreEqual("Supporter is currently offline", result[0].UnavailableReason);
        rescues.Verify(item => item.Update(It.IsAny<RescueRequest>()), Times.Never);
    }

    [TestMethod]
    public async Task InviteSupporterAsync_AddsOnlyTargetedRecipientAndPublishesInvitation()
    {
        var sosId = Guid.CreateVersion7();
        var supporterId = Guid.CreateVersion7();
        var dispatcherId = Guid.CreateVersion7();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var rescues = new Mock<IRescueRepository>();
        var notifications = new Mock<INotificationRepository>();
        var recipients = new Mock<IGenericRepository<NotificationRecipient>>();
        var realtime = new Mock<INotificationRealtimePublisher>();
        var notification = new Notification
        {
            NotificationId = sosId,
            NotificationType = NotificationConstants.SosAlertType,
            Title = "Nearby SOS request",
            Content = "A community member needs support.",
            TargetType = NotificationConstants.SosRequestTarget,
            TargetId = sosId,
            CreatedAt = DateTime.UtcNow,
            LifecycleStatus = NotificationConstants.SentStatus
        };
        NotificationRecipient? addedRecipient = null;
        sosRequests.Setup(repository => repository.GetByRequestIdAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewSos(sosId));
        users.Setup(repository => repository.GetByIdAsync(
                It.Is<object[]>(keys => (Guid)keys[0] == supporterId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(NewSupporter(supporterId, true));
        rescues.Setup(repository => repository.GetActiveBySosAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        rescues.Setup(repository => repository.GetBusySupporterIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        notifications.Setup(repository => repository.GetAppUserRecipientIdsAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        notifications.Setup(repository => repository.GetByIdAsync(
                It.Is<object[]>(keys => (Guid)keys[0] == sosId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);
        recipients.Setup(repository => repository.AddAsync(
                It.IsAny<NotificationRecipient>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationRecipient, CancellationToken>((item, _) => addedRecipient = item)
            .Returns(Task.CompletedTask);
        recipients.Setup(repository => repository.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        realtime.Setup(publisher => publisher.PublishToUserAsync(
                supporterId, It.IsAny<NotificationResponse>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = CreateService(
            sosRequests.Object,
            users.Object,
            rescues.Object,
            notifications.Object,
            recipients.Object,
            realtime.Object);

        var result = await service.InviteSupporterAsync(
            dispatcherId, sosId, supporterId);

        Assert.IsFalse(result.AlreadyInvited);
        Assert.IsNotNull(addedRecipient);
        Assert.AreEqual(sosId, addedRecipient.NotificationId);
        Assert.AreEqual(supporterId, addedRecipient.AppUserId);
        realtime.Verify(publisher => publisher.PublishToUserAsync(
            supporterId, It.IsAny<NotificationResponse>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static DispatcherRescueService CreateService(
        ISosRequestRepository sosRequests,
        IUserRepository users,
        IRescueRepository rescues,
        INotificationRepository notifications,
        IGenericRepository<NotificationRecipient>? recipients = null,
        INotificationRealtimePublisher? realtime = null) => new(
        sosRequests,
        users,
        rescues,
        notifications,
        recipients ?? Mock.Of<IGenericRepository<NotificationRecipient>>(),
        OnlinePresence(),
        realtime ?? Mock.Of<INotificationRealtimePublisher>(),
        TimeProvider.System,
        Mock.Of<ILogger<DispatcherRescueService>>());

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

    private static SosRequest NewSos(Guid id) => new()
    {
        SosRequestId = id,
        RequesterUserId = Guid.CreateVersion7(),
        DangerLevel = "high",
        Status = "pending",
        Location = new Point(106.7, 10.77) { SRID = 4326 },
        TriggeredAt = DateTime.UtcNow
    };

    private static AppUser NewSupporter(Guid id, bool ready) => new()
    {
        AppUserId = id,
        ConnectionCode = id.ToString("N"),
        UserType = "Supporter",
        FullName = ready ? "Ready Supporter" : "Not Ready Supporter",
        AvatarUrl = "https://example.test/supporter.jpg",
        Email = $"{id}@example.test",
        Status = "active",
        SupporterStatus = "active",
        IsAvailableForSupport = ready,
        Address = "Can Tho - Ninh Kieu",
        ProvinceCode = "92",
        CommuneCode = "31117",
        SupportLocation = new Point(106.705, 10.775) { SRID = 4326 },
        SupportLocationCapturedAt = DateTime.UtcNow
    };
}
