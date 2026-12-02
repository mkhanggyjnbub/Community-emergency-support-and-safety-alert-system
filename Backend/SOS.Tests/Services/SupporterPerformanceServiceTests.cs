using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.SupporterPerformance;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterPerformanceServiceTests
{
    [TestMethod]
    [TestCategory("UT162-C01")]
    public async Task GetPerformance_ForDispatcher_ReturnsCompleteMetrics()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        var result = await service.GetPerformanceAsync(Guid.NewGuid(), "Dispatcher", repository.User.AppUserId);
        Assert.AreEqual(40, result.SupportPoints);
        Assert.AreEqual(5, result.AssignedTasks);
        Assert.AreEqual(75m, result.SuccessRate);
    }

    [TestMethod]
    public async Task GetPerformance_ForMapModerator_DoesNotExposeSupportPoints()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        var result = await service.GetPerformanceAsync(Guid.NewGuid(), "MapModerator", repository.User.AppUserId);
        Assert.IsNull(result.SupportPoints);
        Assert.AreEqual(5, result.AssignedTasks);
    }

    [TestMethod]
    public async Task GetPerformance_ForRelatedCustomer_ReturnsPublicMetricsWithoutSupportPoints()
    {
        var repository = new Stub { HasCustomerSupportRelationship = true };
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        var result = await service.GetPerformanceAsync(
            Guid.NewGuid(), "Customer", repository.User.AppUserId);

        Assert.IsNull(result.SupportPoints);
        Assert.AreEqual(5, result.AssignedTasks);
    }

    [TestMethod]
    [TestCategory("UT162-C02")]
    public async Task GetPerformance_ForUnrelatedCustomer_IsForbidden()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetPerformanceAsync(Guid.NewGuid(), "Customer", repository.User.AppUserId));
    }

    [TestMethod]
    public async Task GetPerformance_ForNonSupporterTarget_IsRejected()
    {
        var repository = new Stub();
        repository.User.UserType = "Customer";
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.GetPerformanceAsync(repository.User.AppUserId, "Customer", null));
    }

    [TestMethod]
    public async Task UpdatePoints_ForNonAdministrator_IsForbidden()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => service.UpdatePointsAsync(
            Guid.NewGuid(), "Dispatcher", new(repository.User.AppUserId, 10, "Manual correction", "key")));
    }

    [TestMethod]
    [TestCategory("UT162-C03")]
    public async Task CreateRestoreRequest_ForOwnDeduction_CreatesPendingRequest()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        var result = await service.CreateRestoreRequestAsync(
            repository.User.AppUserId,
            "Supporter",
            new(repository.History.SupportPointHistoryId, "This deduction should be reviewed."));
        Assert.AreEqual("pending", result.Status);
        Assert.IsNotNull(repository.CreatedRequest);
        Assert.IsNull(repository.CreatedRequest.CredibilityHistoryId);
    }

    [TestMethod]
    public async Task CreateRestoreRequest_ForDemotedCustomer_IsAllowedWithoutRestoringRole()
    {
        var repository = new Stub();
        repository.User.UserType = "Customer";
        repository.User.SupporterStatus = "demoted";
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        var result = await service.CreateRestoreRequestAsync(
            repository.User.AppUserId,
            "Customer",
            new(repository.History.SupportPointHistoryId, "Please review this deduction."));

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("Customer", repository.User.UserType);
        Assert.AreEqual("demoted", repository.User.SupporterStatus);
    }

    [TestMethod]
    public async Task DemotedCustomerCanReadOwnPointsAndHistory()
    {
        var repository = new Stub();
        repository.User.UserType = "Customer";
        repository.User.SupporterStatus = "demoted";
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        var points = await service.GetSupportPointsAsync(
            repository.User.AppUserId, "Customer", null);
        var history = await service.GetHistoryAsync(
            repository.User.AppUserId, "Customer", null, 1, 10);

        Assert.AreEqual(40, points.SupportPoints);
        Assert.AreEqual(1, history.TotalItems);
    }

    [TestMethod]
    public async Task GetRestoreRequests_ForAdministrator_ReturnsSupportPointRequests()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        var result = await service.GetRestoreRequestsAsync(
            "Administrator",
            new(Status: "pending"));

        Assert.AreEqual(1, result.TotalItems);
        Assert.AreEqual(repository.RestoreRequest.RestoreRequestId, result.Items[0].RestoreRequestId);
        Assert.AreEqual(10, result.Items[0].DeductedPoints);
    }

    [TestMethod]
    public async Task GetRestoreRequestById_ForSupporter_IsForbidden()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetRestoreRequestByIdAsync(
                "Supporter",
                repository.RestoreRequest.RestoreRequestId));
    }

    [TestMethod]
    [TestCategory("UT162-C04")]
    public async Task ReviewRestoreRequest_Approve_RecordsReviewerAndRestoredPoints()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        var reviewerId = Guid.NewGuid();

        var result = await service.ReviewRestoreRequestAsync(
            reviewerId,
            "Administrator",
            repository.RestoreRequest.RestoreRequestId,
            new("approved", 8, "The deduction was applied incorrectly."));

        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual(8, result.RestoredPoints);
        Assert.AreEqual(reviewerId, result.ReviewedByStaffId);
    }

    [TestMethod]
    public async Task ReviewRestoreRequest_ApproveAboveOriginalDeduction_IsRejected()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(),
                "Administrator",
                repository.RestoreRequest.RestoreRequestId,
                new("approved", 11, "Restore request was reviewed carefully.")));
    }

    [TestMethod]
    public async Task ReviewRestoreRequest_RejectWithRestoredPoints_IsRejected()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(),
                "Administrator",
                repository.RestoreRequest.RestoreRequestId,
                new("rejected", 1, "The original deduction remains valid.")));
    }

    [TestMethod]
    public async Task ReviewRestoreRequest_Reject_LeavesRestoredPointsNull()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        var result = await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(),
            "Administrator",
            repository.RestoreRequest.RestoreRequestId,
            new("rejected", null, "The original deduction remains valid."));

        Assert.AreEqual("rejected", result.Status);
        Assert.IsNull(result.RestoredPoints);
        Assert.IsNotNull(result.ReviewedAt);
    }

    private sealed class Stub : ISupporterPerformanceRepository
    {
        public Task<int> ExpirePointSuspensionsAsync(DateTime now, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task InitializePointsIfMissingAsync(Guid userId, int initialPoints, DateTime changedAt,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public AppUser User { get; } = new()
        {
            AppUserId = Guid.NewGuid(), FullName = "Supporter", UserType = "Supporter",
            SupporterPerformance = new() { CurrentSupportPoints = 40 }
        };
        public SupportPointHistory History { get; }
        public PointRestoreRequest RestoreRequest { get; }
        public PointRestoreRequest? CreatedRequest { get; private set; }
        public bool HasCustomerSupportRelationship { get; init; }

        public Stub()
        {
            History = new SupportPointHistory
            {
                SupportPointHistoryId = Guid.NewGuid(), SupporterUserId = User.AppUserId,
                PointDelta = -10, BalanceAfter = 40, EventType = "violation_penalty", Reason = "Late cancellation",
                IdempotencyKey = "history", CreatedAt = DateTime.UtcNow
            };
            RestoreRequest = new PointRestoreRequest
            {
                RestoreRequestId = Guid.NewGuid(),
                RequesterUserId = User.AppUserId,
                RequesterUser = User,
                SupportPointHistoryId = History.SupportPointHistoryId,
                SupportPointHistory = History,
                RequestContent = "Please review this deduction.",
                Status = "pending",
                CreatedAt = DateTime.UtcNow
            };
        }

        public Task<AppUser?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(User);
        public Task<bool> HasCustomerSupportRelationshipAsync(Guid customerUserId, Guid supporterUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(HasCustomerSupportRelationship);
        public Task<(int Assigned, int Completed, int Cancelled, int Declined, decimal? AverageResponseSeconds)> GetTaskMetricsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult((5, 3, 1, 0, (decimal?)90));
        public Task<(List<SupportPointHistory> Items, int TotalCount)> GetHistoryAsync(Guid userId, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult((new List<SupportPointHistory> { History }, 1));
        public Task<SupportPointHistory?> GetHistoryByIdAsync(Guid historyId, CancellationToken cancellationToken = default) => Task.FromResult<SupportPointHistory?>(History);
        public Task<SupportPointHistory> UpdatePointsAsync(Guid targetUserId, Guid administratorId, int pointDelta, string reason, string idempotencyKey, DateTime changedAt, CancellationToken cancellationToken = default) => Task.FromResult(History);
        public Task<bool> HasPendingRestoreRequestAsync(Guid requesterUserId, Guid historyId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<PointRestoreRequest> AddRestoreRequestAsync(PointRestoreRequest request, CancellationToken cancellationToken = default)
        {
            CreatedRequest = request;
            return Task.FromResult(request);
        }
        public Task<(List<PointRestoreRequest> Items, int TotalCount)> GetPagedRestoreRequestsAsync(Guid? requesterUserId, string? status, int pageNumber, int pageSize, string staffRole, CancellationToken cancellationToken = default) =>
            Task.FromResult((new List<PointRestoreRequest> { RestoreRequest }, 1));
        public Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(Guid restoreRequestId, string staffRole, CancellationToken cancellationToken = default) =>
            Task.FromResult<PointRestoreRequest?>(restoreRequestId == RestoreRequest.RestoreRequestId ? RestoreRequest : null);
        public Task<PointRestoreRequest> ReviewRestoreRequestAsync(Guid restoreRequestId, Guid reviewerStaffId, string staffRole, string decision, int? restoredPoints, string reviewNote, DateTime reviewedAt, CancellationToken cancellationToken = default)
        {
            RestoreRequest.Status = decision;
            RestoreRequest.RestoredPoints = restoredPoints;
            RestoreRequest.ReviewNote = reviewNote;
            RestoreRequest.ReviewedByStaffId = reviewerStaffId;
            RestoreRequest.ReviewedAt = reviewedAt;
            return Task.FromResult(RestoreRequest);
        }
    }
}
