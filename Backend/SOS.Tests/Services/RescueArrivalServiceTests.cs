using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class RescueArrivalServiceTests
{
    [TestMethod]
    [TestCategory("UT302-02")]
    public async Task UT302_02_EvaluateAsync_MarksSupporterArrived_WhenCurrentLocationIsNearRequester()
    {
        var supporterId = Guid.CreateVersion7();
        var rescue = NewRescue(supporterId);
        var repository = new Mock<IRescueRepository>();
        var realtime = new Mock<ISosRealtimePublisher>();
        repository.Setup(item => item.GetArrivalCandidateAsync(
                supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rescue);
        var service = new RescueArrivalService(repository.Object, realtime.Object);

        await service.EvaluateAsync(supporterId, 10.0155, 105.7342);

        Assert.AreEqual("arrived", rescue.Status);
        repository.Verify(item => item.Update(rescue), Times.Once);
        repository.Verify(item => item.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(item => item.PublishRescueStatusChangedAsync(
            rescue.SosRequestId,
            rescue.RescueRequestId,
            "arrived",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT302-01")]
    public async Task UT302_01_EvaluateAsync_KeepsTravellingStatus_WhenCurrentLocationIsOutsideArrivalRadius()
    {
        var supporterId = Guid.CreateVersion7();
        var rescue = NewRescue(supporterId);
        var repository = new Mock<IRescueRepository>();
        var realtime = new Mock<ISosRealtimePublisher>();
        repository.Setup(item => item.GetArrivalCandidateAsync(
                supporterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(rescue);
        var service = new RescueArrivalService(repository.Object, realtime.Object);

        await service.EvaluateAsync(supporterId, 10.0255, 105.7342);

        Assert.AreEqual("accepted", rescue.Status);
        repository.Verify(item => item.Update(It.IsAny<RescueRequest>()), Times.Never);
        repository.Verify(item => item.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        realtime.VerifyNoOtherCalls();
    }

    private static RescueRequest NewRescue(Guid supporterId)
    {
        var sosId = Guid.CreateVersion7();
        return new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = sosId,
            SupporterUserId = supporterId,
            Status = "accepted",
            AssignedAt = DateTime.UtcNow,
            RespondedAt = DateTime.UtcNow,
            SosRequest = new SosRequest
            {
                SosRequestId = sosId,
                Status = "active",
                Location = new Point(105.7342, 10.015472) { SRID = 4326 },
                MessageSnapshot = "Help",
                SettingsSnapshot = "{}",
                DangerLevel = "high"
            }
        };
    }
}
