using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.Exceptions;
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
            Mock.Of<ISosRequestService>(),
            TimeProvider.System, Mock.Of<ISupporterCoordinationRepository>(), new Work());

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
            Mock.Of<ISosRequestService>(),
            TimeProvider.System, Mock.Of<ISupporterCoordinationRepository>(), new Work());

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
        var visibleSos = new Mock<ISosRequestService>();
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
        visibleSos.Setup(service => service.GetActiveForMapAsync(
                supporterId, "USER", "Supporter", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ActiveSosMapResponse
            {
                SosRequestId = sosId,
                RequesterUserId = requesterId,
                RequesterName = "Requester",
                Latitude = 10.77,
                Longitude = 106.70,
                LocationCapturedAt = DateTimeOffset.UtcNow,
                DangerLevel = "high",
                Status = "pending",
                TriggeredAt = DateTimeOffset.UtcNow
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
            visibleSos.Object,
            TimeProvider.System, coordination.Object, new Work());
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
