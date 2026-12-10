using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterPresenceServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 8, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [TestCategory("UT340-01")]
    public async Task UT340_01_SupporterPresenceService_ConnectedAndHeartbeatUseServerTimeAndConnectionIdentity_ConnectedAndHeartbeatUseServerTimeAndConnectionIdentity()
    {
        var supporterId = Guid.CreateVersion7();
        var repository = new Mock<ISupporterPresenceRepository>();
        var service = new SupporterPresenceService(repository.Object, new FixedTimeProvider(Now));

        await service.ConnectedAsync(supporterId, "connection-1");
        await service.HeartbeatAsync(supporterId, "connection-1");

        repository.Verify(item => item.MarkConnectedAsync(
            supporterId, "connection-1", Now.UtcDateTime, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(item => item.MarkHeartbeatAsync(
            supporterId, "connection-1", Now.UtcDateTime, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT340-02")]
    public async Task UT340_02_SupporterPresenceService_GetStatusesUsesNinetySecondLeaseAndKeepsOfflineUsersVisible_GetStatusesUsesNinetySecondLeaseAndKeepsOfflineUsersVisible()
    {
        var onlineId = Guid.CreateVersion7();
        var offlineId = Guid.CreateVersion7();
        var lastHeartbeat = Now.UtcDateTime.AddSeconds(-30);
        var repository = new Mock<ISupporterPresenceRepository>();
        repository.Setup(item => item.GetOnlineSupportersAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, DateTime> { [onlineId] = lastHeartbeat });
        var service = new SupporterPresenceService(repository.Object, new FixedTimeProvider(Now));

        var result = await service.GetStatusesAsync([onlineId, offlineId]);

        Assert.IsTrue(result[onlineId].IsOnline);
        Assert.AreEqual(new DateTimeOffset(lastHeartbeat, TimeSpan.Zero), result[onlineId].LastSeenAt);
        Assert.IsFalse(result[offlineId].IsOnline);
        Assert.IsNull(result[offlineId].LastSeenAt);
        repository.Verify(item => item.GetOnlineSupportersAsync(
            It.IsAny<IReadOnlyCollection<Guid>>(),
            Now.UtcDateTime.AddSeconds(-90),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
