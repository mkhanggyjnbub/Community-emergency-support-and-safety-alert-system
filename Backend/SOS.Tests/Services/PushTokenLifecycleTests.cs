using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Extensions.Options;
using Moq;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.ExternalServices.Firebase;
using SOS.DAL.ExternalServices.Options;
using SOS.Shared.Constants;

namespace SOS.Tests.Services;

[TestClass]
public sealed class PushTokenLifecycleTests
{
    [TestMethod]
    public async Task FirebaseSender_WithoutProjectConfiguration_ReturnsFailureWithoutSending()
    {
        var devices = new Mock<ILoginDeviceRepository>();
        var sender = new FirebaseAdminNotificationPushSender(
            Options.Create(new FirebaseMessagingOptions()), devices.Object,
            NullLogger<FirebaseAdminNotificationPushSender>.Instance);

        var result = await sender.SendEmergencyAsync(
            ["registered-token"], Guid.CreateVersion7(), "Title", "Body",
            "Dispatcher", "Dispatcher", DateTime.UtcNow);

        Assert.AreEqual(0, result.AcceptedCount);
        Assert.AreEqual(1, result.FailedCount);
        devices.Verify(item => item.ClearInvalidPushTokensAsync(
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(AuthConstants.UserLoginType, false)]
    [DataRow(AuthConstants.StaffLoginType, true)]
    public async Task RegisterAndUnregister_AreBoundToAuthenticatedSessionAndOwner(string loginType, bool isStaff)
    {
        var ownerId = Guid.CreateVersion7();
        var sessionId = Guid.CreateVersion7();
        var token = new string('T', 32);
        var devices = new Mock<ILoginDeviceRepository>();
        devices.Setup(item => item.SetPushTokenAsync(sessionId, ownerId, isStaff, token,
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        devices.Setup(item => item.ClearPushTokenAsync(sessionId, ownerId, isStaff,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var service = new NotificationService(
            Mock.Of<INotificationRepository>(), Mock.Of<ISafetyCircleRepository>(),
            Mock.Of<IUserRepository>(), Mock.Of<IStaffRepository>(),
            Mock.Of<INotificationRealtimePublisher>(),
            NullLogger<NotificationService>.Instance,
            loginDevices: devices.Object);

        await service.RegisterPushTokenAsync(ownerId, loginType,
            sessionId, new RegisterPushTokenRequest { Token = token });
        await service.UnregisterPushTokenAsync(ownerId, loginType, sessionId);

        devices.Verify(item => item.SetPushTokenAsync(sessionId, ownerId, isStaff, token,
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        devices.Verify(item => item.ClearPushTokenAsync(sessionId, ownerId, isStaff,
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
