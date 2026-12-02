using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.Exceptions;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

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
        var staleAssignment = new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = Guid.CreateVersion7(),
            SupporterUserId = supporterId,
            Status = "accepted",
            SosRequest = new SosRequest { Status = "resolved" }
        };
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<RescueRequest, bool>> predicate,
                CancellationToken _) => predicate.Compile()(staleAssignment)
                    ? staleAssignment
                    : null);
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
    public async Task GetAvailableAsync_DoesNotReturnSupportersOwnSosFromStaleNotification()
    {
        var supporterId = Guid.CreateVersion7();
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
                RequesterUserId = supporterId,
                RequesterUser = new AppUser { AppUserId = supporterId, FullName = "Same Supporter" },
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

        Assert.IsEmpty(result);
    }

    [TestMethod]
    public async Task GetAvailableAsync_WhenSupporterIsBusy_ReturnsOnlyCurrentRescue()
    {
        var supporterId = Guid.CreateVersion7();
        var currentSosId = Guid.CreateVersion7();
        var otherSosId = Guid.CreateVersion7();
        var currentRescueId = Guid.CreateVersion7();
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
        var busy = new RescueRequest
        {
            RescueRequestId = currentRescueId,
            SosRequestId = currentSosId,
            SupporterUserId = supporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow
        };
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(busy);
        rescues.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<RescueRequest> { busy }, 1));
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { currentSosId, otherSosId }.Select(id => new NotificationRecipient
            {
                AppUserId = supporterId,
                Notification = new Notification
                {
                    NotificationType = "sos_alert",
                    TargetType = "sos_request",
                    TargetId = id
                }
            }).ToArray());
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { currentSosId, otherSosId }.Select(id => new SosRequest
            {
                SosRequestId = id,
                RequesterUserId = Guid.CreateVersion7(),
                RequesterUser = new AppUser { FullName = "Requester" },
                Location = new Point(106.705, 10.775) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }).ToArray());
        var service = new RescueService(
            rescues.Object, sosRequests.Object, users.Object, notifications.Object, TimeProvider.System);

        var result = await service.GetAvailableAsync(supporterId);

        Assert.HasCount(1, result);
        Assert.AreEqual(currentSosId, result[0].SosRequestId);
        Assert.AreEqual(currentRescueId, result[0].RescueRequestId);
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
                    RequesterUser = new AppUser
                    {
                        AppUserId = requesterId,
                        FullName = "Requester",
                        PhoneNumber = "0901234567"
                    },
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
        Assert.AreEqual("0901234567", detail.RequesterPhoneNumber);
        Assert.AreEqual("Need medical help", detail.Message);
        Assert.AreEqual(10.77, detail.Latitude, 0.0001);
        rescues.Verify(repository => repository.GetDetailAsync(
            rescueId, supporterId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT151-C01")]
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
                        LocationCapturedAt = assignedAt.AddMinutes(-2),
                        LastLocation = new Point(106.72, 10.79) { SRID = 4326 },
                        LastLocationCapturedAt = assignedAt.AddMinutes(18),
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
        Assert.AreEqual(10.79, item.Latitude, 0.0001);
        Assert.AreEqual(106.72, item.Longitude, 0.0001);
        Assert.AreEqual(
            assignedAt.AddMinutes(18),
            item.LocationCapturedAt.UtcDateTime);
    }

    [TestMethod]
    [TestCategory("UT151-C02")]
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
    [DataRow(false)]
    [DataRow(true)]
    public async Task AcceptAsync_RecordsSupportAndActivatesPendingSos(bool busy)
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

        var coordination = new Mock<ISupporterCoordinationRepository>();
        coordination.Setup(r => r.BusyAsync(supporterId, null, It.IsAny<CancellationToken>())).ReturnsAsync(busy);
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System,
            realtime.Object,
            lifecycleNotifications.Object,
            coordination: coordination.Object,
            work: new Work());
        if (busy)
        {
            await Assert.ThrowsExactlyAsync<ConflictException>(() => service.AcceptAsync(supporterId, sosId));
            rescues.Verify(r => r.AddAsync(It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
            return;
        }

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
    public async Task AcceptAsync_WhenPrimarySupporterAlreadyAccepted_RejectsSecondPrimarySupporter()
    {
        var supporterId = Guid.CreateVersion7();
        var firstSupporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var primary = new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = sosId,
            SupporterUserId = firstSupporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow.AddMinutes(-1)
        };
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter B",
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((System.Linq.Expressions.Expression<Func<RescueRequest, bool>> predicate,
                CancellationToken _) => predicate.Compile()(primary) ? primary : null);
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                NotificationId = sosId,
                Notification = new Notification
                {
                    NotificationId = sosId,
                    NotificationType = NotificationConstants.SosAlertType,
                    TargetType = NotificationConstants.SosRequestTarget,
                    TargetId = sosId
                }
            }]);
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                Location = new Point(106.70, 10.77) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }]);
        sosRequests.Setup(repository => repository.GetForUpdateAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                Status = "active"
            });
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System);

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.AcceptAsync(supporterId, sosId));

        Assert.AreEqual(
            "This SOS has already been assigned. All available support places have been filled.",
            exception.Message);
        rescues.Verify(repository => repository.AddAsync(
            It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task AcceptAsync_ReinforcementAcceptanceFulfillsRequestAndNotifiesCoordination(int places)
    {
        var supporterId = Guid.CreateVersion7();
        var requestingSupporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var additionalId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        var notifications = new Mock<INotificationRepository>();
        var lifecycleNotifications = new Mock<INotificationService>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        var notificationRecipients = new Mock<IGenericRepository<NotificationRecipient>>();
        var additionalRequest = new AdditionalRescueRequest
        {
            AdditionalRescueRequestId = additionalId,
            SosRequestId = sosId,
            RequestingRescueRequestId = Guid.CreateVersion7(),
            RequestingSupporterUserId = requestingSupporterId,
            Reason = "Need help moving the Customer",
            RequestedSupporterCount = places,
            AcceptedSupporterCount = places - 1,
            Status = "active",
            CreatedAt = DateTime.UtcNow.AddMinutes(-1),
            ExpiresAt = DateTime.UtcNow.AddMinutes(14)
        };
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter B",
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        notifications.Setup(repository => repository.GetNotificationsByRecipientAsync(
                supporterId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient
            {
                AppUserId = supporterId,
                NotificationId = additionalId,
                Notification = new Notification
                {
                    NotificationId = additionalId,
                    NotificationType = NotificationConstants.AdditionalRescueSupportType,
                    TargetType = NotificationConstants.SosRequestTarget,
                    TargetId = sosId
                }
            }]);
        additionalRequests.Setup(repository => repository.GetPageAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(),
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, object>>>(),
                1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([additionalRequest], 1));
        additionalRequests.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(additionalRequest);
        notificationRecipients.Setup(repository => repository.ExistsAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<NotificationRecipient, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        rescues.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null);
        var sos = new SosRequest
        {
            SosRequestId = sosId,
            RequesterUserId = requesterId,
            Status = "active"
        };
        sosRequests.Setup(repository => repository.GetActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterUser = new AppUser { AppUserId = requesterId, FullName = "Requester" },
                Location = new Point(106.70, 10.77) { SRID = 4326 },
                LocationCapturedAt = DateTime.UtcNow,
                DangerLevel = "high",
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }]);
        sosRequests.Setup(repository => repository.GetForUpdateAsync(
                sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(sos);
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            TimeProvider.System,
            lifecycleNotifications: lifecycleNotifications.Object,
            additionalRequests: additionalRequests.Object,
            notificationRecipients: notificationRecipients.Object);

        var response = await service.AcceptAsync(supporterId, sosId);

        Assert.AreEqual("fulfilled", additionalRequest.Status);
        Assert.AreEqual(places, additionalRequest.AcceptedSupporterCount);
        Assert.IsNotNull(additionalRequest.FulfilledAt);
        rescues.Verify(repository => repository.AddAsync(
            It.Is<RescueRequest>(rescue =>
                rescue.AdditionalRescueRequestId == additionalId),
            It.IsAny<CancellationToken>()), Times.Once);
        lifecycleNotifications.Verify(service => service.QueueAdditionalRescueAcceptedAsync(
            requestingSupporterId,
            supporterId,
            "Supporter B",
            sosId,
            response.RescueRequestId,
            additionalId,
            places,
            places,
            It.IsAny<CancellationToken>()), Times.Once);
        // A later invitee must get an explicit full-capacity response, not a hidden-request error.
        var lateId = Guid.NewGuid();
        notifications.Setup(r => r.GetNotificationsByRecipientAsync(lateId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new NotificationRecipient { NotificationId = additionalId, AppUserId = lateId,
                Notification = new Notification { NotificationType = NotificationConstants.AdditionalRescueSupportType,
                    TargetType = NotificationConstants.SosRequestTarget, TargetId = sosId } }]);
        additionalRequests.Setup(r => r.FirstOrDefaultAsync(
            It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AdditionalRescueRequest?)null);
        rescues.SetupSequence(r => r.FirstOrDefaultAsync(
            It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null).ReturnsAsync((RescueRequest?)null)
            .ReturnsAsync(new RescueRequest { SupporterUserId = requestingSupporterId, SosRequestId = sosId, Status = "accepted" });
        var conflict = await Assert.ThrowsExactlyAsync<ConflictException>(() => service.AcceptAsync(lateId, sosId));
        StringAssert.Contains(conflict.Message, "All available support places have been filled");
        Assert.AreEqual(places, additionalRequest.AcceptedSupporterCount);
        rescues.Verify(r => r.AddAsync(It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task AcceptAsync_WhenSupporterHasAnotherActiveRescue_IsRejected()
    {
        var supporterId = Guid.CreateVersion7();
        var requestedSosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var sosRequests = new Mock<ISosRequestRepository>();
        var users = new Mock<IUserRepository>();
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                UserType = "Supporter",
                Status = "active",
                SupporterStatus = "active",
                IsAvailableForSupport = true
            });
        rescues.SetupSequence(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RescueRequest?)null)
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = Guid.CreateVersion7(),
                SosRequestId = Guid.CreateVersion7(),
                SupporterUserId = supporterId,
                Status = "arrived"
            });
        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.AcceptAsync(supporterId, requestedSosId));

        StringAssert.Contains(exception.Message, "current rescue");
        rescues.Verify(repository => repository.AddAsync(
            It.IsAny<RescueRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        sosRequests.Verify(repository => repository.GetForUpdateAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CancelAsync_StoresReasonNotifiesRequesterAndDispatchesReplacement()
    {
        var supporterId = Guid.CreateVersion7();
        var requesterId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var users = new Mock<IUserRepository>();
        var realtime = new Mock<ISosRealtimePublisher>();
        var lifecycleNotifications = new Mock<INotificationService>();
        var dispatch = new Mock<ISosDispatchService>();
        var rescue = new RescueRequest
        {
            RescueRequestId = rescueId,
            SosRequestId = sosId,
            SupporterUserId = supporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow.AddMinutes(-2),
            SosRequest = new SosRequest
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                Status = "active",
                RequesterUser = new AppUser
                {
                    AppUserId = requesterId,
                    FullName = "Requester"
                }
            }
        };
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rescue);
        users.Setup(repository => repository.GetByIdAsync(
                It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser
            {
                AppUserId = supporterId,
                FullName = "Supporter A"
            });
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            users.Object,
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            realtime.Object,
            lifecycleNotifications.Object,
            additionalSupportDispatch: dispatch.Object);

        var result = await service.CancelAsync(
            supporterId,
            rescueId,
            new CancelRescueRequest("Unexpected work emergency"));

        Assert.AreEqual("cancelled", result.Status);
        Assert.AreEqual("Unexpected work emergency", result.CancelReason);
        Assert.AreEqual("cancelled", rescue.Status);
        Assert.AreEqual("Unexpected work emergency", rescue.CancelReason);
        Assert.IsNotNull(rescue.CancelledAt);
        rescues.Verify(repository => repository.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(publisher => publisher.PublishRescueStatusChangedAsync(
            sosId, rescueId, "cancelled", It.IsAny<CancellationToken>()), Times.Once);
        lifecycleNotifications.Verify(notifications => notifications.QueueRescueCancelledAsync(
            requesterId,
            supporterId,
            "Supporter A",
            sosId,
            rescueId,
            "Unexpected work emergency",
            It.IsAny<CancellationToken>()), Times.Once);
        dispatch.Verify(service => service.DispatchAsync(
            rescue.SosRequest,
            true,
            false,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task CancelAsync_RequiresReasonBeforeDatabaseQuery()
    {
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.CancelAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                new CancelRescueRequest("   ")));

        rescues.Verify(repository => repository.GetDetailAsync(
            It.IsAny<Guid>(),
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAdditionalRequestAsync_RecordsReasonCountAndDispatchesAutomatically()
    {
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var notificationId = Guid.CreateVersion7();
        var requestedAt = DateTimeOffset.UtcNow;
        var rescues = new Mock<IRescueRepository>();
        var dispatch = new Mock<ISosDispatchService>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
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
                It.Is<AdditionalRescueRequest>(request =>
                    request.Reason == "Need help moving the Customer" &&
                    request.RequestedSupporterCount == 2 &&
                    request.RequestingRescueRequestId == rescueId),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdditionalSupportDispatchResult(
                notificationId, 2, 1, requestedAt));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: dispatch.Object,
            additionalRequests: additionalRequests.Object);

        var response = await service.CreateAdditionalRequestAsync(
            supporterId,
            rescueId,
            new CreateAdditionalRescueRequest("Need help moving the Customer", 2));

        Assert.AreEqual("Need help moving the Customer", response.Reason);
        Assert.AreEqual(2, response.RequestedSupporterCount);
        Assert.AreEqual("active", response.Status);
        Assert.AreEqual(2, response.SupporterRecipientCount);
        Assert.AreEqual(1, response.DispatcherRecipientCount);
        dispatch.VerifyAll();
    }

    [TestMethod]
    public async Task CreateAdditionalRequestAsync_RejectsInvalidCountBeforeLoadingDetails()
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
                new CreateAdditionalRescueRequest("Need help", 3)));

        rescues.Verify(repository => repository.GetDetailAsync(
            It.IsAny<Guid>(),
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAdditionalRequestAsync_RejectsDuplicateActiveRequest()
    {
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var sosId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var dispatch = new Mock<ISosDispatchService>();
        var additionalRequests = new Mock<IGenericRepository<AdditionalRescueRequest>>();
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueRequest
            {
                RescueRequestId = rescueId,
                SosRequestId = sosId,
                SupporterUserId = supporterId,
                Status = "accepted",
                SosRequest = new SosRequest { SosRequestId = sosId, Status = "active" }
            });
        additionalRequests.Setup(repository => repository.FirstOrDefaultAsync(
                It.IsAny<System.Linq.Expressions.Expression<Func<AdditionalRescueRequest, bool>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AdditionalRescueRequest
            {
                AdditionalRescueRequestId = Guid.CreateVersion7(),
                RequestingRescueRequestId = rescueId,
                Status = "active",
                ExpiresAt = DateTime.UtcNow.AddMinutes(10)
            });
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            additionalSupportDispatch: dispatch.Object,
            additionalRequests: additionalRequests.Object);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.CreateAdditionalRequestAsync(
                supporterId,
                rescueId,
                new CreateAdditionalRescueRequest("Need more help", 1)));

        dispatch.Verify(service => service.RequestAdditionalSupportAsync(
            It.IsAny<SosRequest>(),
            It.IsAny<AdditionalRescueRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitCompletionAsync_UploadsValidatedImageAndStartsCustomerConfirmation()
    {
        var supporterId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = new RescueRequest
        {
            RescueRequestId = rescueId,
            SupporterUserId = supporterId,
            Status = "arrived"
        };
        rescues.Setup(repository => repository.GetDetailAsync(
                rescueId, supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rescue);
        var storage = new CompletionImageStorageStub();
        var confirmationId = Guid.CreateVersion7();
        var confirmationStartedAt = DateTimeOffset.UtcNow;
        var confirmationExpiresAt = confirmationStartedAt.AddMinutes(5);
        var completionWorkflow = new Mock<ISosCompletionService>();
        completionWorkflow.Setup(service => service.StartAsync(
                rescueId,
                supporterId,
                storage.Url,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosCompletionConfirmationResponse(
                confirmationId,
                rescueId,
                1,
                "pending",
                confirmationStartedAt,
                confirmationExpiresAt,
                null,
                null,
                null,
                null));
        var bytes = new byte[] { 255, 216, 255, 0, 255, 217 };
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System,
            completionImages: storage,
            completionWorkflow: completionWorkflow.Object);

        var result = await service.SubmitCompletionAsync(
            supporterId,
            rescueId,
            new SubmitRescueCompletionRequest
            {
                Image = new MemoryStream(bytes),
                ImageFileName = "completion.jpg",
                ImageContentType = "image/jpeg",
                ImageSizeBytes = bytes.Length
            });

        Assert.AreEqual("reserved", result.Status);
        Assert.AreEqual("reserved", rescue.Status);
        Assert.AreEqual(confirmationId, result.ConfirmationId);
        Assert.AreEqual(confirmationExpiresAt, result.ConfirmationExpiresAt);
        Assert.AreEqual(1, storage.UploadCount);
        completionWorkflow.Verify(service => service.StartAsync(
            rescueId,
            supporterId,
            storage.Url,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ReviewCompletionAsync_ApprovesThroughAtomicRepositoryWithReward()
    {
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                true,
                "Verified",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                false,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    DispatcherStaffId = dispatcherId,
                    Status = "completed",
                    RewardReviewStatus = "approved"
                },
                5,
                false,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, " Verified "));

        Assert.AreEqual("completed", result.Status);
        Assert.AreEqual("approved", result.RewardReviewStatus);
        Assert.AreEqual(5, result.AwardedPoints);
        rescues.VerifyAll();
    }

    [TestMethod]
    public async Task GetReviewDetailAsync_ShowsZeroPointApprovalAndRequiresPairOverride()
    {
        var rescueId = Guid.CreateVersion7();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescue.SupporterUser = new AppUser { AppUserId = rescue.SupporterUserId, FullName = "Supporter" };
        rescue.SosRequest.Location = new NetTopologySuite.Geometries.Point(106.7, 10.8) { SRID = 4326 };
        var priorApproval = new ApprovedRescueReward(
            Guid.CreateVersion7(), rescue.SosRequest.RequesterUserId, "Requester", 0, DateTime.UtcNow.AddHours(-1));
        var policy = CreateRewardPolicyData(rescue, samePairRewardsLast24Hours: 1)
            with { RecentRewards = [priorApproval], LastSamePairRewardAt = priorApproval.ReviewedAt };
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(policy);
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = (await service.GetReviewDetailAsync(rescueId)).RewardPolicy!;

        Assert.AreEqual(0, result.PointsAwardedToday);
        Assert.AreEqual(1, result.SamePairRewardsLast24Hours);
        Assert.AreEqual(1, result.SamePairRewardsLast30Days);
        Assert.IsTrue(result.RequiresPairOverride);
        var history = result.RecentRewards.Single();
        Assert.AreEqual(priorApproval.RescueRequestId, history.RescueRequestId);
        Assert.AreEqual(0, history.AwardedPoints);
    }

    [TestMethod]
    public async Task ReviewCompletionAsync_RequiresOverrideForRewardedPairWithin24Hours()
    {
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue, samePairRewardsLast24Hours: 1));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, "Verified")));

        VerifyNoReviewPersistence(rescues);
    }

    [TestMethod]
    public async Task ReviewCompletionAsync_AllowsPairOverrideWithoutSeparateReason()
    {
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescue = CreatePendingReviewRescue(rescueId);
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue, samePairRewardsLast24Hours: 1));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                true,
                "Verified",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                true,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    Status = "completed",
                    RewardReviewStatus = "approved"
                },
                5,
                true,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, "Verified", true));

        Assert.IsTrue(result.PairLimitOverridden);
        rescues.VerifyAll();
    }

    [TestMethod]
    public async Task ReviewCompletionAsync_AllowsAwardBeyondDailyReviewThreshold()
    {
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue, pointsAwardedToday: 50));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                true,
                "Verified",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                false,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    Status = "completed",
                    RewardReviewStatus = "approved"
                },
                5,
                false,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(true, "Verified"));

        Assert.AreEqual(5, result.AwardedPoints);
        Assert.AreEqual("approved", result.RewardReviewStatus);
    }

    [TestMethod]
    public async Task ReviewCompletionAsync_RejectWithoutReasonIsRejectedBeforeDatabaseCall()
    {
        var rescues = new Mock<IRescueRepository>();
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.ReviewCompletionAsync(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                new ReviewRescueCompletionRequest(false, " ")));

        VerifyNoReviewPersistence(rescues);
    }

    [TestMethod]
    public async Task ReviewCompletionAsync_RejectionKeepsRescueCompletedAndAwardsNoPoints()
    {
        var dispatcherId = Guid.CreateVersion7();
        var rescueId = Guid.CreateVersion7();
        var rescues = new Mock<IRescueRepository>();
        var rescue = CreatePendingReviewRescue(rescueId);
        rescues.Setup(repository => repository.GetRewardPolicyDataAsync(
                rescueId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateRewardPolicyData(rescue));
        rescues.Setup(repository => repository.ReviewCompletionAsync(
                rescueId,
                dispatcherId,
                false,
                "Evidence is unclear",
                5,
                50,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>(),
                false,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RescueReviewPersistenceResult(
                new RescueRequest
                {
                    RescueRequestId = rescueId,
                    Status = "completed",
                    RewardReviewStatus = "rejected"
                },
                0,
                false,
                false));
        var service = new RescueService(
            rescues.Object,
            Mock.Of<ISosRequestRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<INotificationRepository>(),
            TimeProvider.System);

        var result = await service.ReviewCompletionAsync(
            dispatcherId,
            rescueId,
            new ReviewRescueCompletionRequest(false, "Evidence is unclear"));

        Assert.AreEqual("completed", result.Status);
        Assert.AreEqual("rejected", result.RewardReviewStatus);
        Assert.AreEqual(0, result.AwardedPoints);
    }

    private static void VerifyNoReviewPersistence(Mock<IRescueRepository> rescues) =>
        rescues.Verify(repository => repository.ReviewCompletionAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<string?>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
            It.IsAny<DateTime>(), It.IsAny<bool>(), It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Never);

    private static RescueRequest CreatePendingReviewRescue(Guid rescueId)
    {
        var requester = new AppUser { AppUserId = Guid.CreateVersion7(), FullName = "Requester" };
        return new RescueRequest
        {
            RescueRequestId = rescueId,
            SosRequestId = Guid.CreateVersion7(),
            SupporterUserId = Guid.CreateVersion7(),
            Status = "completed",
            RewardReviewStatus = "pending",
            CompletionImageUrl = "https://example.test/proof.jpg",
            CompletionSubmittedAt = DateTime.UtcNow,
            SosRequest = new SosRequest
            {
                RequesterUserId = requester.AppUserId,
                RequesterUser = requester
            }
        };
    }

    private static RescueRewardPolicyData CreateRewardPolicyData(
        RescueRequest rescue,
        int pointsAwardedToday = 0,
        int samePairRewardsLast24Hours = 0) => new(
        rescue,
        pointsAwardedToday,
        samePairRewardsLast24Hours,
        samePairRewardsLast24Hours > 0 ? DateTime.UtcNow.AddHours(-1) : null,
        samePairRewardsLast24Hours,
        0,
        0,
        0,
        []);

    private sealed class CompletionImageStorageStub : IRescueCompletionImageStorage
    {
        public string Url { get; } = "https://example.test/rescue-completion.jpg";
        public int UploadCount { get; private set; }

        public Task<string> UploadAsync(
            string publicId,
            Stream content,
            string fileName,
            CancellationToken cancellationToken)
        {
            UploadCount++;
            return Task.FromResult(Url);
        }

        public Task DeleteAsync(string publicId, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
    private sealed class Work : IAuthUnitOfWork
    {
        public Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
        {
            Assert.IsTrue(key.StartsWith("coordination:supporter:"));
            return operation(cancellationToken);
        }
    }

}
