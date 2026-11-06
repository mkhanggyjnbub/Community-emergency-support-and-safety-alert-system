using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.Exceptions;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class RescueServiceTests
{
    [TestMethod]
    public async Task GetAvailableAsync_ReturnsAnonymousSummaryWithCoarseDistance()
    {
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true,
                SupportLocation = new Point(106.70, 10.77) { SRID = 4326 }
            });
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                Notification = new Notification
                {
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = sosId
                }
            }]);
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Hidden requester" },
                Location = new Point(106.705, 10.775) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "pending",
                TriggeredAt = DateTime.UtcNow
            }]);
        rescues.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest>(), 0));
        var service = new RescueService(
            rescues.Object, sosRequests.Object, users.Object, notifications.Object, TimeProvider.System);

        var result = await service.GetAvailableAsync(supporterId);

        Assert.HasCount(1, result);
        Assert.AreEqual("Within 1 km", result[0].DistanceBand);
        Assert.IsNull(typeof(SOS.BLL.DTOs.Rescue.AvailableRescueResponse).GetProperty("RequesterName"));
        Assert.IsNull(typeof(SOS.BLL.DTOs.Rescue.AvailableRescueResponse).GetProperty("Latitude"));
    }

    [TestMethod]
    public async Task GetDetailAsync_ReturnsProtectedDetailsOnlyFromOwnedAssignmentQuery()
    {
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = rescueId,
                SosRequestId = sosId,
                SupporterUserId = supporterId,
                Status = "accepted",
                AssignedAt = now,
                RespondedAt = now,
                SosRequest = new SosRequest
                {
                    SosRequestId = sosId,
                    RequesterUserId = requesterId,
                    RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                    MessageSnapshot = "Need medical help",
                    Location = new Point(106.7, 10.77) { SRID = 4326 },
                    LocationCapturedAt = now,
                    DangerLevel = "high",
                    Status = "active",
                    TriggeredAt = now.AddMinutes(-2)
                }
            });
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var detail = await service.GetDetailAsync(supporterId, rescueId);

        Assert.AreEqual("Requester", detail.RequesterName);
        Assert.AreEqual("Need medical help", detail.Message);
        Assert.AreEqual(10.77, detail.Latitude, 0.0001);
        rescues.Verify(repository => repository.GetDetailAsync(
            rescueId, supporterId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task GetHistoryAsync_ReturnsOnlyRepositoryPageWithMappedSosDetails()
    {
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var assignedAt = new DateTime(2026, 11, 3, 8, 30, 0, DateTimeKind.Utc);
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetHistoryAsync(
                supporterId, 2, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest>
            {
                new()
                {
                    RescueRequestId = rescueId,
                    SosRequestId = sosId,
                    SupporterUserId = supporterId,
                    Status = "completed",
                    AssignedAt = assignedAt,
                    RespondedAt = assignedAt.AddMinutes(1),
                    CompletedAt = assignedAt.AddMinutes(20),
                    SosRequest = new SosRequest
                    {
                        SosRequestId = sosId,
                        RequesterUserId = requesterId,
                        MessageSnapshot = "Need medical help",
                        DangerLevel = "high",
                        Status = "resolved",
                        Location = new Point(106.7, 10.77) { SRID = 4326 },
                        TriggeredAt = assignedAt.AddMinutes(-2),
                        RequesterUser = new AppUser
                        {
                            AppUserId = requesterId,
                            FullName = "Requester",
                            AvatarUrl = "https://example.test/avatar.png"
                        }
                    }
                }
            }, 11));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var response = await service.GetHistoryAsync(supporterId, 2, 10);

        Assert.AreEqual(11, response.TotalCount);
        Assert.AreEqual(2, response.Page);
        Assert.AreEqual(2, response.TotalPages);
        Assert.HasCount(1, response.Items);
        var item = response.Items[0];
        Assert.AreEqual(rescueId, item.RescueRequestId);
        Assert.AreEqual(requesterId, item.RequesterUserId);
        Assert.AreEqual("Requester", item.RequesterName);
        Assert.AreEqual("completed", item.RescueStatus);
        Assert.AreEqual(10.77, item.Latitude, 0.0001);
        Assert.AreEqual(106.7, item.Longitude, 0.0001);
    }

    [TestMethod]
    public async Task GetHistoryAsync_InvalidPaginationIsRejectedBeforeDatabaseQuery()
    {
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.GetHistoryAsync(Guid.CreateVersion7(), 0, 101));

        rescues.Verify(repository => repository.GetHistoryAsync(
            It.IsAny<Guid>(),
            It.IsAny<int>(),
            It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task AcceptAsync_RecordsSupportAndActivatesPendingSos()
    {
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var realtime = new Mock<ISosRealtimePublisher>();
        var lifecycleNotifications = new Mock<INotificationService>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter A",
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        sosRequests.Setup(repository => repository.GetActiveAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                Location = new Point(106.70, 10.77) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "pending",
                TriggeredAt = DateTime.UtcNow
            }]);
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                NotificationId = sosId,
                Notification = new Notification
                {
                    NotificationId = sosId,
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = sosId
                }
            }]);
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null);
        var sos = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            Status = "pending"
        };
        sosRequests.Setup(repository => repository.GetForUpdateAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sos);

        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System,
            realtime.Object,
            lifecycleNotifications.Object);

        var response = await service.AcceptAsync(supporterId, sosId);

        Assert.AreEqual(sosId, response.SosRequestId);
        Assert.AreEqual("accepted", response.Status);
        Assert.AreEqual("active", sos.Status);
        rescues.Verify(repository => repository.AddAsync(
            It.Is<RescueRequest>(request =>
                request.SupporterUserId == supporterId &&
                request.SosRequestId == sosId &&
                request.Status == "accepted"),
            It.IsAny<CancellationToken>()), Times.Once);
        rescues.Verify(repository => repository.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(publisher => publisher.PublishRescueStatusChangedAsync(
            sosId,
            response.RescueRequestId,
            "accepted",
            It.IsAny<CancellationToken>()), Times.Once);
        lifecycleNotifications.Verify(service => service.QueueRescueAcceptedAsync(
            requesterId,
            supporterId,
            "Supporter A",
            sosId,
            response.RescueRequestId,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task CreateAdditionalRequestAsync_UsesOwnedActiveAssignmentAndSelectedAudience()
    {
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var notificationId = Guid.CreateVersion7();
        var requestedAt = DateTimeOffset.UtcNow;
        var rescues = new Mock<IRescueRepository>();
        var dispatch = new Mock<ISosDispatchService>();
        var sos = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = Guid.CreateVersion7(),
            Status = "active",
            DangerLevel = "high",
            Location = new Point(106.7, 10.77) { SRID = 4326 }
        };
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = rescueId,
                SosRequestId = sosId,
                SupporterUserId = supporterId,
                Status = "accepted",
                SosRequest = sos
            });
        dispatch.Setup(service => service.RequestAdditionalSupportAsync(
                sos,
                rescueId,
                supporterId,
                true,
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdditionalSupportDispatchResult(
                notificationId, 2, 1, requestedAt));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: dispatch.Object);

        var response = await service.CreateAdditionalRequestAsync(
            supporterId,
            rescueId,
            new CreateAdditionalRescueRequest("both"));

        Assert.AreEqual(notificationId, response.NotificationId);
        Assert.AreEqual("both", response.Audience);
        Assert.AreEqual(2, response.SupporterRecipientCount);
        Assert.AreEqual(1, response.DispatcherRecipientCount);
        dispatch.VerifyAll();
    }

    [TestMethod]
    public async Task CreateAdditionalRequestAsync_RejectsUnknownAudienceBeforeLoadingDetails()
    {
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: Mock.Of<ISosDispatchService>());

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.CreateAdditionalRequestAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                new CreateAdditionalRescueRequest("everyone")));

        rescues.Verify(repository => repository.GetDetailAsync(
            It.IsAny<Guid>(),
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }
}
