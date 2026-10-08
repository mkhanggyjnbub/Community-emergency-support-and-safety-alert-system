using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CredibilityServiceTests
{
    [TestMethod]
    [DataRow("Customer")]
    [DataRow("Supporter")]
    public async Task CreateRestoreRequestAsync_ForEligibleOwner_CreatesPendingRequest(string role)
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var repository = new CredibilityRepositoryStub(history);
        var service = new CredibilityService(repository);

        var result = await service.CreateRestoreRequestAsync(
            userId,
            role,
            new CreateCredibilityRestoreRequestDto(history.HistoryId, "  The deduction was applied incorrectly.  "));

        Assert.IsNotNull(repository.CreatedRequest);
        Assert.AreEqual(userId, result.RequesterUserId);
        Assert.AreEqual(history.HistoryId, result.CredibilityHistoryId);
        Assert.AreEqual("The deduction was applied incorrectly.", result.RequestContent);
        Assert.AreEqual("pending", result.Status);
        Assert.IsNull(repository.CreatedRequest.SupportPointHistoryId);
    }

    [TestMethod]
    public async Task CreateRestoreRequestAsync_WhenHistoryBelongsToAnotherUser_IsForbidden()
    {
        var history = Deduction(Guid.NewGuid());
        var service = new CredibilityService(new CredibilityRepositoryStub(history));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.CreateRestoreRequestAsync(
                Guid.NewGuid(),
                "Customer",
                new CreateCredibilityRestoreRequestDto(history.HistoryId, "This deduction is not correct.")));
    }

    [TestMethod]
    public async Task CreateRestoreRequestAsync_WhenHistoryIsNotDeduction_IsRejected()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        history.PointDelta = 5;
        var service = new CredibilityService(new CredibilityRepositoryStub(history));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateRestoreRequestAsync(
                userId,
                "Supporter",
                new CreateCredibilityRestoreRequestDto(history.HistoryId, "Please review this point change.")));
    }

    [TestMethod]
    public async Task CreateRestoreRequestAsync_WhenPendingRequestExists_ReturnsConflict()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var service = new CredibilityService(new CredibilityRepositoryStub(history, hasPendingRequest: true));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateRestoreRequestAsync(
                userId,
                "Customer",
                new CreateCredibilityRestoreRequestDto(history.HistoryId, "Please review this deduction again.")));
    }

    [TestMethod]
    public async Task CreateRestoreRequestAsync_WhenRoleIsNotEligible_IsForbidden()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var service = new CredibilityService(new CredibilityRepositoryStub(history));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.CreateRestoreRequestAsync(
                userId,
                "Staff",
                new CreateCredibilityRestoreRequestDto(history.HistoryId, "Please review this deduction again.")));
    }

    [TestMethod]
    public async Task CreateRestoreRequestAsync_WhenContentIsTooShort_IsRejected()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var service = new CredibilityService(new CredibilityRepositoryStub(history));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateRestoreRequestAsync(
                userId,
                "Customer",
                new CreateCredibilityRestoreRequestDto(history.HistoryId, "Too short")));
    }

    private static CredibilityHistory Deduction(Guid userId) => new()
    {
        HistoryId = Guid.NewGuid(),
        UserId = userId,
        PointDelta = -10,
        BalanceAfter = 75,
        Reason = "Incorrect report",
        IdempotencyKey = Guid.NewGuid().ToString(),
        CreatedAt = DateTime.UtcNow
    };

    private sealed class CredibilityRepositoryStub(
        CredibilityHistory? history,
        bool hasPendingRequest = false) : ICredibilityRepository
    {
        public PointRestoreRequest? CreatedRequest { get; private set; }

        public Task<CredibilityHistory?> GetCredibilityHistoryByIdAsync(
            Guid historyId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(history?.HistoryId == historyId ? history : null);

        public Task<bool> HasPendingRestoreRequestAsync(
            Guid requesterUserId,
            Guid credibilityHistoryId,
            CancellationToken cancellationToken = default) => Task.FromResult(hasPendingRequest);

        public Task<PointRestoreRequest> AddRestoreRequestAsync(
            PointRestoreRequest request,
            CancellationToken cancellationToken = default)
        {
            CreatedRequest = request;
            return Task.FromResult(request);
        }

        public Task<AppUser?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AppUser?> GetUserCredibilityWithHistoryAsync(
            Guid userId,
            int maxHistoryCount = 10,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<(List<CredibilityHistory> Items, int TotalCount)> GetPagedCredibilityHistoryAsync(
            Guid userId,
            int pageNumber,
            int pageSize,
            DateTime? fromDate,
            DateTime? toDate,
            string? searchReason,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<AppUser> UpdateUserCredibilityPointAsync(
            Guid targetUserId,
            int pointDelta,
            string reason,
            Guid? ruleId = null,
            string? idempotencyKey = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
