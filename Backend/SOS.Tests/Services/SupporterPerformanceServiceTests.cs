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
    public async Task UpdatePoints_ForNonAdministrator_IsForbidden()
    {
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => service.UpdatePointsAsync(
            Guid.NewGuid(), "Dispatcher", new(repository.User.AppUserId, 10, "Manual correction", "key")));
    }

    [TestMethod]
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

    private sealed class Stub : ISupporterPerformanceRepository
    {
        public AppUser User { get; } = new()
        {
            AppUserId = Guid.NewGuid(), FullName = "Supporter", UserType = "Supporter",
            SupporterPerformance = new() { CurrentSupportPoints = 40 }
        };
        public SupportPointHistory History { get; }
        public PointRestoreRequest? CreatedRequest { get; private set; }

        public Stub()
        {
            History = new SupportPointHistory
            {
                SupportPointHistoryId = Guid.NewGuid(), SupporterUserId = User.AppUserId,
                PointDelta = -10, BalanceAfter = 40, EventType = "penalty", Reason = "Late cancellation",
                IdempotencyKey = "history", CreatedAt = DateTime.UtcNow
            };
        }

        public Task<AppUser?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(User);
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
    }
}
