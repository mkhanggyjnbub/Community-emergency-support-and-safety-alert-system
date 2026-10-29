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
    [DataRow("Administrator")]
    [DataRow("Dispatcher")]
    public async Task GetCurrentCredibilityAsync_ForAuthorizedStaff_CanViewAnotherUser(string role)
    {
        var staffId = Guid.NewGuid();
        var user = Requester();
        user.CredibilityScore = 74;
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        var result = await service.GetCurrentCredibilityAsync(
            staffId,
            role,
            new CredibilityRequestDto(user.AppUserId));

        Assert.AreEqual(user.AppUserId, result.UserId);
        Assert.AreEqual(74, result.CredibilityScore);
    }

    [TestMethod]
    public async Task GetCurrentCredibilityAsync_ForMapModerator_CannotViewAnotherUser()
    {
        var user = Requester();
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetCurrentCredibilityAsync(
                Guid.NewGuid(),
                "MapModerator",
                new CredibilityRequestDto(user.AppUserId)));
    }

    [TestMethod]
    public async Task UpdateCredibilityPointAsync_ForAdministrator_ForwardsAuditFields()
    {
        var user = Requester();
        var ruleId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid().ToString("N");
        var repository = new CredibilityRepositoryStub(null, user: user);
        var service = new CredibilityService(repository);

        await service.UpdateCredibilityPointAsync(
            Guid.NewGuid(),
            "Administrator",
            new UpdateCredibilityRequestDto(user.AppUserId, -5, "  Verified violation  ", ruleId, idempotencyKey));

        Assert.AreEqual(ruleId, repository.LastRuleId);
        Assert.AreEqual(idempotencyKey, repository.LastIdempotencyKey);
        Assert.AreEqual("Verified violation", repository.LastUpdateReason);
    }

    [TestMethod]
    public async Task UpdateCredibilityPointAsync_ForStaff_IsForbidden()
    {
        var user = Requester();
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.UpdateCredibilityPointAsync(
                Guid.NewGuid(),
                "Staff",
                new UpdateCredibilityRequestDto(user.AppUserId, -5, "Verified violation")));
    }

    [TestMethod]
    public async Task GetCurrentCredibilityAsync_ForCustomer_CannotViewAnotherUser()
    {
        var user = Requester();
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetCurrentCredibilityAsync(
                Guid.NewGuid(),
                "Customer",
                new CredibilityRequestDto(user.AppUserId)));
    }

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
    public async Task CreateRestoreRequestAsync_WhenDeductionWasApproved_ReturnsConflict()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        history.PointRestoreRequests.Add(new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = userId,
            CredibilityHistoryId = history.HistoryId,
            Status = "approved",
            RestoredPoints = 10,
            RequestContent = "The deduction was incorrect.",
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
            ReviewedAt = DateTime.UtcNow
        });
        var service = new CredibilityService(new CredibilityRepositoryStub(history));

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateRestoreRequestAsync(
                userId,
                "Customer",
                new CreateCredibilityRestoreRequestDto(history.HistoryId, "Please restore the same deduction again.")));

        StringAssert.Contains(exception.Message, "already been restored");
    }

    [TestMethod]
    public async Task GetCredibilityHistoryAsync_IncludesLatestRestoreRequestStatus()
    {
        var user = Requester();
        var history = Deduction(user.AppUserId);
        history.PointRestoreRequests.Add(new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = user.AppUserId,
            CredibilityHistoryId = history.HistoryId,
            Status = "approved",
            RestoredPoints = 7,
            ReviewNote = "Partially restored after review.",
            RequestContent = "Please review this deduction.",
            CreatedAt = DateTime.UtcNow.AddMinutes(-10),
            ReviewedAt = DateTime.UtcNow
        });
        var service = new CredibilityService(new CredibilityRepositoryStub(history, user: user));

        var result = await service.GetCredibilityHistoryAsync(
            user.AppUserId,
            "Customer",
            new CredibilityHistoryRequestDto(PageNumber: 1, PageSize: 10));

        Assert.AreEqual("approved", result.Items[0].RestoreRequestStatus);
        Assert.AreEqual(7, result.Items[0].RestoredPoints);
        Assert.AreEqual("Partially restored after review.", result.Items[0].RestoreReviewNote);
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

    [TestMethod]
    public async Task GetRestoreRequestsAsync_ForAdministrator_ReturnsMappedRequests()
    {
        var requester = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            FullName = "Test Customer",
            Email = "customer@example.test",
            UserType = "Customer"
        };
        var history = Deduction(requester.AppUserId);
        var restoreRequest = new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = requester.AppUserId,
            RequesterUser = requester,
            CredibilityHistoryId = history.HistoryId,
            CredibilityHistory = history,
            RequestContent = "Please review this deduction.",
            Status = "pending",
            CreatedAt = DateTime.UtcNow
        };
        var service = new CredibilityService(
            new CredibilityRepositoryStub(history, restoreRequests: [restoreRequest]));

        var result = await service.GetRestoreRequestsAsync(
            "Administrator",
            new CredibilityRestoreRequestListRequestDto(requester.AppUserId, "PENDING", 1, 10));

        Assert.AreEqual(1, result.TotalItems);
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual(restoreRequest.RestoreRequestId, result.Items[0].RestoreRequestId);
        Assert.AreEqual(history.PointDelta, result.Items[0].PointDelta);
        Assert.AreEqual(requester.FullName, result.Items[0].RequesterName);
    }

    [TestMethod]
    public async Task GetRestoreRequestsAsync_ForNonAdministrator_IsForbidden()
    {
        var service = new CredibilityService(new CredibilityRepositoryStub(null));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetRestoreRequestsAsync(
                "Dispatcher",
                new CredibilityRestoreRequestListRequestDto()));
    }

    [TestMethod]
    public async Task GetRestoreRequestsAsync_WithInvalidStatus_IsRejected()
    {
        var service = new CredibilityService(new CredibilityRepositoryStub(null));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetRestoreRequestsAsync(
                "Administrator",
                new CredibilityRestoreRequestListRequestDto(Status: "closed")));
    }

    [TestMethod]
    public async Task ReviewRestoreRequestAsync_WhenApproved_DefaultsToFullDeduction()
    {
        var requester = Requester();
        var restoreRequest = PendingRestoreRequest(requester, -12);
        var repository = new CredibilityRepositoryStub(
            restoreRequest.CredibilityHistory,
            restoreRequests: [restoreRequest]);
        var service = new CredibilityService(repository);

        var result = await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(),
            "Administrator",
            restoreRequest.RestoreRequestId,
            new ReviewCredibilityRestoreRequestDto("approved", "The deduction was incorrect."));

        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual(12, result.RestoredPoints);
        Assert.AreEqual(12, repository.LastRestoredPoints);
        Assert.AreEqual(
            "Credibility points restored: The deduction was incorrect.",
            repository.LastHistoryReason);
    }

    [TestMethod]
    public async Task ReviewRestoreRequestAsync_WhenRejected_DoesNotRestorePoints()
    {
        var requester = Requester();
        var restoreRequest = PendingRestoreRequest(requester, -8);
        var repository = new CredibilityRepositoryStub(
            restoreRequest.CredibilityHistory,
            restoreRequests: [restoreRequest]);
        var service = new CredibilityService(repository);

        var result = await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(),
            "Administrator",
            restoreRequest.RestoreRequestId,
            new ReviewCredibilityRestoreRequestDto("rejected", "The original deduction remains valid.", 8));

        Assert.AreEqual("rejected", result.Status);
        Assert.IsNull(result.RestoredPoints);
        Assert.IsNull(repository.LastRestoredPoints);
    }

    [TestMethod]
    public async Task ReviewRestoreRequestAsync_WhenPointsExceedDeduction_IsRejected()
    {
        var requester = Requester();
        var restoreRequest = PendingRestoreRequest(requester, -10);
        var service = new CredibilityService(new CredibilityRepositoryStub(
            restoreRequest.CredibilityHistory,
            restoreRequests: [restoreRequest]));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(),
                "Administrator",
                restoreRequest.RestoreRequestId,
                new ReviewCredibilityRestoreRequestDto("approved", "Partial restoration review.", 11)));
    }

    [TestMethod]
    public async Task ReviewRestoreRequestAsync_WhenAlreadyReviewed_ReturnsConflict()
    {
        var requester = Requester();
        var restoreRequest = PendingRestoreRequest(requester, -10);
        restoreRequest.Status = "approved";
        var service = new CredibilityService(new CredibilityRepositoryStub(
            restoreRequest.CredibilityHistory,
            restoreRequests: [restoreRequest]));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(),
                "Administrator",
                restoreRequest.RestoreRequestId,
                new ReviewCredibilityRestoreRequestDto("approved", "Attempt to review again.")));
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

    private static AppUser Requester() => new()
    {
        AppUserId = Guid.NewGuid(),
        FullName = "Test Customer",
        Email = "customer@example.test",
        UserType = "Customer"
    };

    private static PointRestoreRequest PendingRestoreRequest(AppUser requester, int pointDelta)
    {
        var history = Deduction(requester.AppUserId);
        history.PointDelta = pointDelta;
        return new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = requester.AppUserId,
            RequesterUser = requester,
            CredibilityHistoryId = history.HistoryId,
            CredibilityHistory = history,
            RequestContent = "Please review this deduction.",
            Status = "pending",
            CreatedAt = DateTime.UtcNow
        };
    }

    private sealed class CredibilityRepositoryStub(
        CredibilityHistory? history,
        bool hasPendingRequest = false,
        IReadOnlyList<PointRestoreRequest>? restoreRequests = null,
        AppUser? user = null) : ICredibilityRepository
    {
        public PointRestoreRequest? CreatedRequest { get; private set; }
        public int? LastRestoredPoints { get; private set; }
        public string? LastHistoryReason { get; private set; }
        public Guid? LastRuleId { get; private set; }
        public string? LastIdempotencyKey { get; private set; }
        public string? LastUpdateReason { get; private set; }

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

        public Task<(List<PointRestoreRequest> Items, int TotalCount)> GetPagedRestoreRequestsAsync(
            Guid? requesterUserId,
            string? status,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            var filtered = (restoreRequests ?? [])
                .Where(request => !requesterUserId.HasValue || request.RequesterUserId == requesterUserId.Value)
                .Where(request => string.IsNullOrWhiteSpace(status) || request.Status == status)
                .ToList();
            return Task.FromResult((filtered, filtered.Count));
        }

        public Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(
            Guid restoreRequestId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((restoreRequests ?? []).FirstOrDefault(
                request => request.RestoreRequestId == restoreRequestId));

        public Task<PointRestoreRequest> ReviewRestoreRequestAsync(
            Guid restoreRequestId,
            Guid reviewerStaffId,
            string decision,
            int? restoredPoints,
            string reviewNote,
            string historyReason,
            DateTime reviewedAt,
            CancellationToken cancellationToken = default)
        {
            var request = (restoreRequests ?? []).Single(item => item.RestoreRequestId == restoreRequestId);
            LastRestoredPoints = restoredPoints;
            LastHistoryReason = historyReason;
            request.Status = decision;
            request.RestoredPoints = restoredPoints;
            request.ReviewNote = reviewNote;
            request.ReviewedByStaffId = reviewerStaffId;
            request.ReviewedAt = reviewedAt;
            return Task.FromResult(request);
        }

        public Task<AppUser?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(user?.AppUserId == userId ? user : null);

        public Task<AppUser?> GetUserCredibilityWithHistoryAsync(
            Guid userId,
            int maxHistoryCount = 10,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(user?.AppUserId == userId ? user : null);

        public Task<(List<CredibilityHistory> Items, int TotalCount)> GetPagedCredibilityHistoryAsync(
            Guid userId,
            int pageNumber,
            int pageSize,
            DateTime? fromDate,
            DateTime? toDate,
            string? searchReason,
            CancellationToken cancellationToken = default)
        {
            var items = history is not null && history.UserId == userId
                ? new List<CredibilityHistory> { history }
                : [];
            return Task.FromResult((items, items.Count));
        }

        public Task<AppUser> UpdateUserCredibilityPointAsync(
            Guid targetUserId,
            int pointDelta,
            string reason,
            Guid? ruleId = null,
            string? idempotencyKey = null,
            CancellationToken cancellationToken = default)
        {
            LastRuleId = ruleId;
            LastIdempotencyKey = idempotencyKey;
            LastUpdateReason = reason;
            return Task.FromResult(user ?? throw new KeyNotFoundException());
        }
    }
}
