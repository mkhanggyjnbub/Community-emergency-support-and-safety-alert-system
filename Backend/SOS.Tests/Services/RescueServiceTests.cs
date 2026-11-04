using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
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
    public async Task AcceptAsync_RecordsSupportAndActivatesPendingSos()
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

        var service = new RescueService(
            rescues.Object,
            sosRequests.Object,
            users.Object,
            notifications.Object,
            visibleSos.Object,
            TimeProvider.System);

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
}
