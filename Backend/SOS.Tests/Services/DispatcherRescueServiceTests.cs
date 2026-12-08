using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class DispatcherRescueServiceTests
{
    [TestMethod]
    [TestCategory("UT224-01")]
    public async Task UT224_01_GetAdditionalRequestsAsync_ActiveRequest_ReturnsDispatcherContext()
    {
        // Chức năng và mục đích: Dispatcher xem yêu cầu cứu hộ bổ sung đang active.
        // Arrange: yêu cầu cần hai Supporter, một đã nhận. Act: xem danh sách. Assert: đúng SOS, người yêu cầu, mức nguy hiểm và số đã nhận.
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
                    RequestingSupporterUser = new AppUser
                    {
                        AppUserId = supporterId,
                        FullName = "Ready Supporter"
                    },
                    SosRequest = new SosRequest
                    {
                        SosRequestId = sosId,
                        DangerLevel = "high",
                        Status = "pending",
                        Location = new Point(106.7, 10.77) { SRID = 4326 }
                    },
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
            Mock.Of<ISupporterCoordinationService>(),
            TimeProvider.System);

        var result = await service.GetAdditionalRequestsAsync();

        Assert.HasCount(1, result);
        Assert.AreEqual(sosId, result[0].SosRequestId);
        Assert.AreEqual("Ready Supporter", result[0].RequestingSupporterName);
        Assert.AreEqual("high", result[0].DangerLevel);
        Assert.AreEqual(1, result[0].AcceptedSupporterCount);
    }

    [TestMethod]
    [TestCategory("UT226-01")]
    public async Task UT226_01_InviteSupporterAsync_InvitationUsesPendingAssignmentAndRetryReturnsSameAssignment_InvitationUsesPendingAssignmentAndRetryReturnsSameAssignment()
    {
        var sosId = Guid.NewGuid(); var owner = Guid.NewGuid(); var dispatcher = Guid.NewGuid();
        var coordination = new Mock<ISupporterCoordinationService>();
        var assignment = new SupportAssignment(Guid.NewGuid(), sosId, owner, "Supporter", "Requester", "pending", DateTime.UtcNow, null, 10, 106);
        coordination.Setup(c => c.AssignmentsAsync(sosId, null, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<SupportAssignment>());
        coordination.Setup(c => c.AssignAsync(dispatcher, It.Is<AssignSupporterRequest>(r => r.SosRequestId == sosId && r.SupporterId == owner && r.RadiusKm == 10), It.IsAny<CancellationToken>())).ReturnsAsync(assignment);
        var service = new DispatcherRescueService(Mock.Of<ISosRequestRepository>(), Mock.Of<IUserRepository>(), Mock.Of<IRescueRepository>(), coordination.Object, TimeProvider.System);
        var first = await service.InviteSupporterAsync(dispatcher, sosId, owner);
        Assert.IsFalse(first.AlreadyInvited);
        coordination.Setup(c => c.AssignmentsAsync(sosId, null, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { assignment });
        var retry = await service.InviteSupporterAsync(dispatcher, sosId, owner);
        Assert.IsTrue(retry.AlreadyInvited);
        Assert.AreEqual(first.InvitedAt, retry.InvitedAt);
        coordination.Verify(c => c.AssignAsync(dispatcher, It.IsAny<AssignSupporterRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [TestMethod]
    [TestCategory("UT225-02")]
    public async Task UT225_02_GetSupportersAsync_CandidatesRejectMissingStaleFutureGpsBusyAndSelfAndSortEligibleNearestFirst_CandidatesRejectMissingStaleFutureGpsBusyAndSelfAndSortEligibleNearestFirst()
    {
        var sosId = Guid.NewGuid(); var requester = Guid.NewGuid(); var near = Supporter(106.001); var far = Supporter(106.02);
        var missing = Supporter(106); missing.SupportLocation = null;
        var stale = Supporter(106); stale.SupportLocationCapturedAt = DateTime.UtcNow.AddMinutes(-7);
        var future = Supporter(106); future.SupportLocationCapturedAt = DateTime.UtcNow.AddMinutes(2);
        var busy = Supporter(106); var self = Supporter(106); self.AppUserId = requester;
        var invalid = Supporter(190); var outside = Supporter(107);
        var users = new Mock<IUserRepository>(); var sos = new Mock<ISosRequestRepository>(); var rescues = new Mock<IRescueRepository>();
        users.Setup(r => r.GetUsersAsync("Supporter", null, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { far, missing, stale, future, busy, self, invalid, outside, near });
        sos.Setup(r => r.GetByRequestIdAsync(sosId, It.IsAny<CancellationToken>())).ReturnsAsync(new SosRequest { SosRequestId = sosId, RequesterUserId = requester, Status = "pending", Location = new Point(106,10) });
        rescues.Setup(r => r.GetActiveBySosAsync(sosId, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<RescueRequest>());
        rescues.Setup(r => r.GetBusySupporterIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new HashSet<Guid> { busy.AppUserId });
        rescues.Setup(r => r.GetPageAsync(It.IsAny<Expression<Func<RescueRequest,bool>>>(), It.IsAny<Expression<Func<RescueRequest,object>>>(), 1, 100, It.IsAny<CancellationToken>())).ReturnsAsync((Array.Empty<RescueRequest>(), 0));
        var coordination = new Mock<ISupporterCoordinationService>();
        coordination.Setup(c => c.AssignmentsAsync(sosId, null, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<SupportAssignment>());
        var service = new DispatcherRescueService(sos.Object, users.Object, rescues.Object, coordination.Object, TimeProvider.System);
        var result = await service.GetSupportersAsync(sosId);
        CollectionAssert.AreEqual(new[] { near.AppUserId, far.AppUserId }, result.Where(r => r.CanInvite).Select(r => r.SupporterUserId).ToArray());
        Assert.IsNull(result.Single(r => r.SupporterUserId == missing.AppUserId).DistanceKm);
        Assert.IsNull(result.Single(r => r.SupporterUserId == invalid.AppUserId).DistanceKm);
        Assert.IsTrue(result.Where(r => !r.CanInvite).All(r => !string.IsNullOrEmpty(r.UnavailableReason)));
    }

    [TestMethod]
    [TestCategory("UT225-01")]
    public async Task UT225_01_GetSupportersAsync_CandidatesIncludeDeclinedResponsesBeyondFirstRepositoryPage_CandidatesIncludeDeclinedResponsesBeyondFirstRepositoryPage()
    {
        var sosId = Guid.NewGuid(); var supporter = Supporter(106.001);
        var users = new Mock<IUserRepository>(); var sos = new Mock<ISosRequestRepository>(); var rescues = new Mock<IRescueRepository>();
        users.Setup(r => r.GetUsersAsync("Supporter", null, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(new[] { supporter });
        sos.Setup(r => r.GetByRequestIdAsync(sosId, It.IsAny<CancellationToken>())).ReturnsAsync(new SosRequest { SosRequestId = sosId, RequesterUserId = Guid.NewGuid(), Status = "active", Location = new Point(106, 10) });
        rescues.Setup(r => r.GetActiveBySosAsync(sosId, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<RescueRequest>());
        rescues.Setup(r => r.GetBusySupporterIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync(new HashSet<Guid>());
        rescues.Setup(r => r.GetPageAsync(It.IsAny<Expression<Func<RescueRequest, bool>>>(), It.IsAny<Expression<Func<RescueRequest, object>>>(), 1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Enumerable.Range(0, 100).Select(_ => new RescueRequest { SupporterUserId = Guid.NewGuid() }).ToArray(), 101));
        rescues.Setup(r => r.GetPageAsync(It.IsAny<Expression<Func<RescueRequest, bool>>>(), It.IsAny<Expression<Func<RescueRequest, object>>>(), 2, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new[] { new RescueRequest { SupporterUserId = supporter.AppUserId, Status = "declined" } }, 101));
        var coordination = new Mock<ISupporterCoordinationService>();
        coordination.Setup(c => c.AssignmentsAsync(sosId, null, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<SupportAssignment>());
        var service = new DispatcherRescueService(sos.Object, users.Object, rescues.Object, coordination.Object, TimeProvider.System);
        var result = await service.GetSupportersAsync(sosId);
        Assert.IsFalse(result.Single().CanInvite);
        Assert.AreEqual("Already declined or cancelled this SOS", result.Single().UnavailableReason);
        rescues.Verify(r => r.GetPageAsync(It.IsAny<Expression<Func<RescueRequest, bool>>>(), It.IsAny<Expression<Func<RescueRequest, object>>>(), It.IsAny<int>(), It.Is<int>(size => size > 100), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT225-03")]
    public async Task UT225_03_GetSupportersAsync_ProbationSupporterIsExposedOnlyAsDispatcherRecoveryCandidate_ProbationSupporterIsExposedOnlyAsDispatcherRecoveryCandidate()
    {
        var sosId = Guid.NewGuid();
        var probation = Supporter(106.001);
        probation.SupporterStatus = "probation";
        probation.IsAvailableForSupport = false;
        var users = new Mock<IUserRepository>();
        var sos = new Mock<ISosRequestRepository>();
        var rescues = new Mock<IRescueRepository>();
        users.Setup(r => r.GetUsersAsync("Supporter", null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([probation]);
        sos.Setup(r => r.GetByRequestIdAsync(sosId, It.IsAny<CancellationToken>())).ReturnsAsync(
            new SosRequest { SosRequestId = sosId, RequesterUserId = Guid.NewGuid(), Status = "active", Location = new Point(106, 10) });
        rescues.Setup(r => r.GetActiveBySosAsync(sosId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        rescues.Setup(r => r.GetBusySupporterIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        rescues.Setup(r => r.GetPageAsync(It.IsAny<Expression<Func<RescueRequest, bool>>>(),
                It.IsAny<Expression<Func<RescueRequest, object>>>(), 1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Array.Empty<RescueRequest>(), 0));
        var coordination = new Mock<ISupporterCoordinationService>();
        coordination.Setup(c => c.AssignmentsAsync(sosId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await new DispatcherRescueService(
            sos.Object, users.Object, rescues.Object, coordination.Object, TimeProvider.System)
            .GetSupportersAsync(sosId);

        Assert.IsTrue(result.Single().CanInvite);
        Assert.IsTrue(result.Single().IsRecoveryCandidate);
        Assert.IsFalse(result.Single().IsReadyToHelp);
    }

    private static AppUser Supporter(double longitude) => new() {
        AppUserId = Guid.NewGuid(), UserType = "Supporter", Status = "active", SupporterStatus = "active",
        FullName = "Supporter", CredibilityScore = 100, IsAvailableForSupport = true, SupportLocation = new Point(longitude,10),
        SupportLocationCapturedAt = DateTime.UtcNow
    };
}
