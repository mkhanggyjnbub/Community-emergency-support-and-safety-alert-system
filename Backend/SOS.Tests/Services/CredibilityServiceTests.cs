using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CredibilityServiceTests
{
    /// <summary>
    /// UT030-01 - Xem điểm uy tín: Administrator xem người dùng khác có điểm 74.
    /// Kỳ vọng: trả đúng UserId và điểm; loại Normal; BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT030-01")]
    public async Task UT030_01_GetCurrentCredibilityAsync_AdministratorViewsOtherUser_ReturnsScore()
        => await AssertAuthorizedStaffCanViewAnotherUserAsync("Administrator");

    /// <summary>
    /// UT030-08 - Xem điểm uy tín: Dispatcher xem người dùng khác có điểm 74.
    /// Kỳ vọng: trả đúng UserId và điểm; loại Normal; BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT030-08")]
    public async Task UT030_08_GetCurrentCredibilityAsync_DispatcherViewsOtherUser_ReturnsScore()
        => await AssertAuthorizedStaffCanViewAnotherUserAsync("Dispatcher");

    private static async Task AssertAuthorizedStaffCanViewAnotherUserAsync(string role)
    {
        // Arrange: Tạo người dùng có điểm 74 và nhân viên theo vai trò của case.
        var staffId = Guid.NewGuid();
        var user = Requester();
        user.CredibilityScore = 74;
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        // Act: Nhân viên yêu cầu xem điểm của người dùng khác.
        var result = await service.GetCurrentCredibilityAsync(
            staffId,
            role,
            new CredibilityRequestDto(user.AppUserId));

        // Assert: Dịch vụ trả đúng người dùng và điểm, không thay bằng dữ liệu của nhân viên.
        Assert.AreEqual(user.AppUserId, result.UserId);
        Assert.AreEqual(74, result.CredibilityScore);
    }

    [TestMethod]
    [TestCategory("UT030-07")]
    public async Task UT030_07_GetCurrentCredibilityAsync_ForMapModerator_CannotViewAnotherUser()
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
    [TestCategory("UT223-01")]
    public async Task UT223_01_UpdateCredibilityPointAsync_AdministratorChange_ForwardsAuditFields()
    {
        // Chức năng và mục đích: cập nhật điểm uy tín có dữ liệu truy vết.
        // Arrange: Administrator, quy tắc và khóa idempotency. Act: trừ 5 điểm. Assert: repository nhận đúng rule, khóa và lý do đã trim.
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
    [TestCategory("UT223-03")]
    public async Task UT223_03_UpdateCredibilityPointAsync_UpdateCredibilityPointAsyncPassesAppliedPreviousAndNewScoresToLevelChangeServi_UpdateCredibilityPointAsyncPassesAppliedPreviousAndNewScoresToLevelChangeService()
    {
        var user = Requester();
        user.CredibilityScore = 49;
        user.CredibilityHistories.Add(new CredibilityHistory
        {
            HistoryId = Guid.NewGuid(),
            UserId = user.AppUserId,
            PointDelta = -2,
            BalanceAfter = 49,
            Reason = "Manual correction",
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            CreatedAt = DateTime.UtcNow
        });
        var levelChanges = new Mock<ICredibilityLevelChangeService>();
        var service = new CredibilityService(
            new CredibilityRepositoryStub(null, user: user),
            levelChangeService: levelChanges.Object);

        await service.UpdateCredibilityPointAsync(
            Guid.NewGuid(),
            "Administrator",
            new UpdateCredibilityRequestDto(user.AppUserId, -2, "Manual correction"));

        levelChanges.Verify(service => service.NotifyIfLevelChangedAsync(
            user.AppUserId,
            51,
            49,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT223-02")]
    public async Task UT223_02_UpdateCredibilityPointAsync_ForStaff_IsForbidden()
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
    [TestCategory("UT030-02")]
    public async Task UT030_02_GetCurrentCredibilityAsync_ForCustomer_CannotViewAnotherUser()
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
    [TestCategory("UT030-03")]
    public async Task UT030_03_GetCurrentCredibilityAsync_WhenTargetDoesNotExist_ThrowsKeyNotFound()
    {
        var userId = Guid.NewGuid();
        var service = new CredibilityService(new CredibilityRepositoryStub(null));

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetCurrentCredibilityAsync(userId, "Customer", new CredibilityRequestDto(null)));

        Assert.AreEqual($"User with ID '{userId}' was not found.", exception.Message);
    }

    [TestMethod]
    [TestCategory("UT030-04")]
    public async Task UT030_04_GetCurrentCredibilityAsync_WithScoreAtExcellentBoundary_ReturnsExcellent()
    {
        var user = Requester();
        user.CredibilityScore = 90;
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        var result = await service.GetCurrentCredibilityAsync(
            user.AppUserId, "Customer", new CredibilityRequestDto(null));

        Assert.AreEqual(90, result.CredibilityScore);
        Assert.AreEqual("Excellent", result.CredibilityStatus);
    }

    [TestMethod]
    [TestCategory("UT030-05")]
    public async Task UT030_05_GetCurrentCredibilityAsync_WithScoreImmediatelyBelowExcellent_ReturnsGood()
    {
        var user = Requester();
        user.CredibilityScore = 89;
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        var result = await service.GetCurrentCredibilityAsync(
            user.AppUserId, "Customer", new CredibilityRequestDto(null));

        Assert.AreEqual(89, result.CredibilityScore);
        Assert.AreEqual("Good", result.CredibilityStatus);
    }

    [TestMethod]
    [TestCategory("UT030-06")]
    public async Task UT030_06_GetCurrentCredibilityAsync_WithZeroScore_ReturnsCritical()
    {
        var user = Requester();
        user.CredibilityScore = 0;
        var service = new CredibilityService(new CredibilityRepositoryStub(null, user: user));

        var result = await service.GetCurrentCredibilityAsync(
            user.AppUserId, "Customer", new CredibilityRequestDto(null));

        Assert.AreEqual(0, result.CredibilityScore);
        Assert.AreEqual("Critical", result.CredibilityStatus);
    }

    /// <summary>
    /// UT031-01 - Tạo yêu cầu phục hồi uy tín: Customer sở hữu lịch sử bị trừ điểm.
    /// Kỳ vọng: tạo yêu cầu pending, nội dung được trim và không có SupportPointHistoryId;
    /// loại Normal; BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT031-01")]
    public async Task UT031_01_CreateRestoreRequestAsync_CustomerOwnsDeduction_CreatesPendingRequest()
        => await AssertEligibleOwnerCreatesPendingRequestAsync("Customer");

    /// <summary>
    /// UT031-11 - Tạo yêu cầu phục hồi uy tín: Supporter sở hữu lịch sử bị trừ điểm.
    /// Kỳ vọng: tạo yêu cầu pending với lịch sử và nội dung chuẩn hóa; loại Normal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT031-11")]
    public async Task UT031_11_CreateRestoreRequestAsync_SupporterOwnsDeduction_CreatesPendingRequest()
        => await AssertEligibleOwnerCreatesPendingRequestAsync("Supporter");

    private static async Task AssertEligibleOwnerCreatesPendingRequestAsync(string role)
    {
        // Arrange: Chuẩn bị lịch sử trừ điểm thuộc chính tài khoản của vai trò này.
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var repository = new CredibilityRepositoryStub(history);
        var service = new CredibilityService(repository);

        // Act: Gửi nội dung có khoảng trắng ở đầu và cuối để kiểm tra chuẩn hóa.
        var result = await service.CreateRestoreRequestAsync(
            userId,
            role,
            new CreateCredibilityRestoreRequestDto(history.HistoryId, "  The deduction was applied incorrectly.  "));

        // Assert: Yêu cầu pending được lưu đúng chủ sở hữu và không gắn lịch sử điểm Supporter.
        Assert.IsNotNull(repository.CreatedRequest);
        Assert.AreEqual(userId, result.RequesterUserId);
        Assert.AreEqual(history.HistoryId, result.CredibilityHistoryId);
        Assert.AreEqual("The deduction was applied incorrectly.", result.RequestContent);
        Assert.AreEqual("pending", result.Status);
        Assert.IsNull(repository.CreatedRequest.SupportPointHistoryId);
    }

    [TestMethod]
    [TestCategory("UT031-02")]
    public async Task UT031_02_CreateRestoreRequestAsync_WhenHistoryBelongsToAnotherUser_IsForbidden()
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
    [TestCategory("UT031-03")]
    public async Task UT031_03_CreateRestoreRequestAsync_WhenHistoryIsNotDeduction_IsRejected()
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
    [TestCategory("UT031-04")]
    public async Task UT031_04_CreateRestoreRequestAsync_WhenPendingRequestExists_ReturnsConflict()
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
    [TestCategory("UT031-09")]
    public async Task UT031_09_CreateRestoreRequestAsync_WhenDeductionWasApproved_ReturnsConflict()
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
    [TestCategory("UT222-01")]
    public async Task UT222_01_GetCredibilityHistoryAsync_ApprovedRestore_ShowsLatestReview()
    {
        // Chức năng và mục đích: xem lịch sử uy tín cùng kết quả yêu cầu phục hồi mới nhất.
        // Arrange: một khoản trừ có yêu cầu đã duyệt hoàn 7 điểm. Act: xem lịch sử. Assert: trạng thái, điểm và ghi chú duyệt đúng.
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
    [TestCategory("UT031-05")]
    public async Task UT031_05_CreateRestoreRequestAsync_WhenRoleIsNotEligible_IsForbidden()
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
    [TestCategory("UT031-06")]
    public async Task UT031_06_CreateRestoreRequestAsync_WhenContentIsTooShort_IsRejected()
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
    [TestCategory("UT031-07")]
    public async Task UT031_07_CreateRestoreRequestAsync_WithMinimumContentLength_CreatesRequest()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var repository = new CredibilityRepositoryStub(history);
        var service = new CredibilityService(repository);

        var result = await service.CreateRestoreRequestAsync(
            userId, "Customer",
            new CreateCredibilityRestoreRequestDto(history.HistoryId, "1234567890"));

        Assert.AreEqual("1234567890", result.RequestContent);
        Assert.AreEqual("pending", result.Status);
        Assert.IsNotNull(repository.CreatedRequest);
    }

    [TestMethod]
    [TestCategory("UT031-08")]
    public async Task UT031_08_CreateRestoreRequestAsync_WithMaximumContentLength_CreatesRequest()
    {
        var userId = Guid.NewGuid();
        var history = Deduction(userId);
        var repository = new CredibilityRepositoryStub(history);
        var service = new CredibilityService(repository);
        var content = new string('R', 2000);

        var result = await service.CreateRestoreRequestAsync(
            userId, "Supporter",
            new CreateCredibilityRestoreRequestDto(history.HistoryId, content));

        Assert.AreEqual(2000, result.RequestContent.Length);
        Assert.AreEqual(content, repository.CreatedRequest!.RequestContent);
    }

    [TestMethod]
    [TestCategory("UT031-10")]
    public async Task UT031_10_CreateRestoreRequestAsync_WhenHistoryDoesNotExist_ThrowsWithoutCreatingRequest()
    {
        var userId = Guid.NewGuid();
        var historyId = Guid.NewGuid();
        var repository = new CredibilityRepositoryStub(null);
        var service = new CredibilityService(repository);

        var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.CreateRestoreRequestAsync(
                userId, "Customer",
                new CreateCredibilityRestoreRequestDto(historyId, "Please review this deduction.")));

        StringAssert.Contains(exception.Message, historyId.ToString());
        Assert.IsNull(repository.CreatedRequest);
    }

    [TestMethod]
    [TestCategory("UT032-01")]
    public async Task UT032_01_GetRestoreRequestsAsync_Administrator_ReturnsPendingRequests()
    {
        // Chức năng và mục đích: Administrator xem các yêu cầu hoàn điểm đang chờ.
        // Arrange: một yêu cầu pending có lịch sử trừ điểm. Act: lọc PENDING. Assert: trả đúng ID, số lượng và dữ liệu người nộp.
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
    [DataRow("MapModerator", DisplayName = "UT033_10_ReviewRestoreRequestAsync_RestoreReviewUsesStaffScopeForListsDetailsAndUpdatesMapModerator_RestoreReviewUsesStaffScopeForListsDetailsAndUpdates")]
    [DataRow("Dispatcher", DisplayName = "UT033_09_ReviewRestoreRequestAsync_RestoreReviewUsesStaffScopeForListsDetailsAndUpdatesDispatcher_RestoreReviewUsesStaffScopeForListsDetailsAndUpdates")]
    public async Task RestoreReview_UsesStaffScopeForListsDetailsAndUpdates(string role)
    {
        var user = new AppUser { AppUserId = Guid.NewGuid(), FullName = "Requester", Email = "requester@example.test", UserType = "Customer" };
        var request = PendingRestoreRequest(user, -5);
        var sourceReportId = Guid.NewGuid();
        request.CredibilityHistory!.ViolationRecord = new ViolationRecord { SourceReportId = sourceReportId };
        var repository = new CredibilityRepositoryStub(null, restoreRequests: [request]) { RestoreRequestStaffRole = role };
        var service = new CredibilityService(repository);

        var list = await service.GetRestoreRequestsAsync(role, new());
        Assert.AreEqual(role, repository.LastListStaffRole);
        Assert.AreEqual(sourceReportId, list.Items.Single().SourceReportId);

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => service.ReviewRestoreRequestAsync(
            Guid.NewGuid(), "Administrator", request.RestoreRequestId, new("rejected", "Check original report.")));
        Assert.AreEqual(0, repository.ReviewCallCount);

        var detail = await service.GetRestoreRequestAsync(role, request.RestoreRequestId, default);
        Assert.AreEqual(sourceReportId, detail.SourceReportId);
        await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(), role, request.RestoreRequestId, new("rejected", "Check original report."));
        Assert.AreEqual(role, repository.LastReviewStaffRole);
    }

    [TestMethod]
    [TestCategory("UT032-02")]
    public async Task UT032_02_GetRestoreRequestsAsync_ForCustomer_IsForbidden()
    {
        var service = new CredibilityService(new CredibilityRepositoryStub(null));

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetRestoreRequestsAsync(
                "Customer",
                new CredibilityRestoreRequestListRequestDto()));
    }

    [TestMethod]
    [TestCategory("UT032-03")]
    public async Task UT032_03_GetRestoreRequestsAsync_WithInvalidStatus_IsRejected()
    {
        var service = new CredibilityService(new CredibilityRepositoryStub(null));

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetRestoreRequestsAsync(
                "Administrator",
                new CredibilityRestoreRequestListRequestDto(Status: "closed")));
    }

    [TestMethod]
    [TestCategory("UT032-04")]
    public async Task UT032_04_GetRestoreRequestsAsync_WithMaximumPageSize_PassesThroughAndCalculatesPages()
    {
        var repository = new CredibilityRepositoryStub(null)
        {
            RestoreTotalCountOverride = 101
        };
        var service = new CredibilityService(repository);

        var result = await service.GetRestoreRequestsAsync(
            "Administrator",
            new CredibilityRestoreRequestListRequestDto(PageNumber: 1, PageSize: 100));

        Assert.AreEqual(1, repository.LastRestorePageNumber);
        Assert.AreEqual(100, repository.LastRestorePageSize);
        Assert.AreEqual(100, result.PageSize);
        Assert.AreEqual(2, result.TotalPages);
    }

    [TestMethod]
    [TestCategory("UT032-05")]
    public async Task UT032_05_GetRestoreRequestsAsync_WithOutOfRangePaging_ResetsToDefaults()
    {
        var repository = new CredibilityRepositoryStub(null);
        var service = new CredibilityService(repository);

        var result = await service.GetRestoreRequestsAsync(
            "Admin",
            new CredibilityRestoreRequestListRequestDto(PageNumber: 0, PageSize: 101));

        Assert.AreEqual(1, repository.LastRestorePageNumber);
        Assert.AreEqual(10, repository.LastRestorePageSize);
        Assert.AreEqual(1, result.PageNumber);
        Assert.AreEqual(10, result.PageSize);
    }

    [TestMethod]
    [TestCategory("UT033-11")]
    public async Task UT033_11_ReviewRestoreRequestAsync_ForPenaltyAppeal_RejectsManualRefund()
    {
        var restoreRequest = PendingRestoreRequest(Requester(), -12);
        var history = restoreRequest.CredibilityHistory!;
        history.IdempotencyKey = ViolationRecord.AppealAnchorPrefix + Guid.NewGuid();
        var repository = new CredibilityRepositoryStub(history, restoreRequests: [restoreRequest]);
        var service = new CredibilityService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.ReviewRestoreRequestAsync(
            Guid.NewGuid(), "Administrator", restoreRequest.RestoreRequestId,
            new ReviewCredibilityRestoreRequestDto("approved", "Review completed.", 5)));

        Assert.AreEqual("pending", restoreRequest.Status);
    }

    [TestMethod]
    [TestCategory("UT033-01")]
    public async Task UT033_01_ReviewRestoreRequestAsync_Approve_RestoresFullDeduction()
    {
        // Chức năng và mục đích: duyệt yêu cầu phục hồi điểm uy tín.
        // Arrange: yêu cầu pending từ khoản trừ 12 điểm. Act: Administrator duyệt. Assert: hoàn đủ 12 điểm và lưu lý do lịch sử.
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
    [TestCategory("UT033-08")]
    public async Task UT033_08_ReviewRestoreRequestAsync_WhenApproved_PassesPreviousAndNewScoresToLevelChangeService()
    {
        var requester = Requester();
        requester.CredibilityScore = 49;
        var restoreRequest = PendingRestoreRequest(requester, -1);
        var repository = new CredibilityRepositoryStub(
            restoreRequest.CredibilityHistory,
            restoreRequests: [restoreRequest]);
        var levelChanges = new Mock<ICredibilityLevelChangeService>();
        var service = new CredibilityService(
            repository,
            levelChangeService: levelChanges.Object);

        await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(),
            "Administrator",
            restoreRequest.RestoreRequestId,
            new ReviewCredibilityRestoreRequestDto("approved", "The deduction was incorrect."));

        levelChanges.Verify(service => service.NotifyIfLevelChangedAsync(
            requester.AppUserId,
            49,
            50,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT033-02")]
    public async Task UT033_02_ReviewRestoreRequestAsync_WhenRejected_DoesNotRestorePoints()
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
    [TestCategory("UT033-03")]
    public async Task UT033_03_ReviewRestoreRequestAsync_WhenPointsExceedDeduction_IsRejected()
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
    [TestCategory("UT033-04")]
    public async Task UT033_04_ReviewRestoreRequestAsync_WhenAlreadyReviewed_ReturnsConflict()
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

    [TestMethod]
    [TestCategory("UT033-05")]
    public async Task UT033_05_ReviewRestoreRequestAsync_ForNonAdministrator_RejectsBeforeLookup()
    {
        var repository = new CredibilityRepositoryStub(null);
        var service = new CredibilityService(repository);

        var exception = await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(), "Customer", Guid.NewGuid(),
                new ReviewCredibilityRestoreRequestDto("approved", "Valid review note.")));

        Assert.AreEqual("A staff role is required to manage restore requests.", exception.Message);
        Assert.AreEqual(0, repository.GetRestoreRequestCallCount);
        Assert.AreEqual(0, repository.ReviewCallCount);
    }

    [TestMethod]
    [TestCategory("UT033-06")]
    public async Task UT033_06_ReviewRestoreRequestAsync_WithMinimumRestoredPoints_PersistsOnePoint()
    {
        var requester = Requester();
        var restoreRequest = PendingRestoreRequest(requester, -10);
        var repository = new CredibilityRepositoryStub(
            restoreRequest.CredibilityHistory, restoreRequests: [restoreRequest]);
        var service = new CredibilityService(repository);

        var result = await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(), "Administrator", restoreRequest.RestoreRequestId,
            new ReviewCredibilityRestoreRequestDto("approved", "Valid review note.", 1));

        Assert.AreEqual(1, result.RestoredPoints);
        Assert.AreEqual(1, repository.LastRestoredPoints);
        Assert.AreEqual(1, repository.ReviewCallCount);
    }

    [TestMethod]
    [TestCategory("UT033-07")]
    public async Task UT033_07_ReviewRestoreRequestAsync_WhenHistoryIsMissing_RejectsBeforeReviewWrite()
    {
        var requester = Requester();
        var restoreRequest = new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = requester.AppUserId,
            RequesterUser = requester,
            RequestContent = "Please review this deduction.",
            Status = "pending",
            CreatedAt = DateTime.UtcNow
        };
        var repository = new CredibilityRepositoryStub(null, restoreRequests: [restoreRequest]);
        var service = new CredibilityService(repository);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(), "Administrator", restoreRequest.RestoreRequestId,
                new ReviewCredibilityRestoreRequestDto("approved", "Valid review note.")));

        Assert.AreEqual("The restore request is missing its credibility history entry.", exception.Message);
        Assert.AreEqual(0, repository.ReviewCallCount);
    }

    [TestMethod]
    [DataRow(7, 8, 9, DisplayName = "UT122_05_CheckInAsync_CheckInAsyncUsesProgressiveSevenDayRewards789_CheckInAsyncUsesProgressiveSevenDayRewards")]
    [DataRow(14, 9, 10, DisplayName = "UT122_02_CheckInAsync_CheckInAsyncUsesProgressiveSevenDayRewards14910_CheckInAsyncUsesProgressiveSevenDayRewards")]
    [DataRow(21, 10, 10, DisplayName = "UT122_03_CheckInAsync_CheckInAsyncUsesProgressiveSevenDayRewards211010_CheckInAsyncUsesProgressiveSevenDayRewards")]
    [DataRow(28, 10, 10, DisplayName = "UT122_04_CheckInAsync_CheckInAsyncUsesProgressiveSevenDayRewards281010_CheckInAsyncUsesProgressiveSevenDayRewards")]
    public async Task CheckInAsync_UsesProgressiveSevenDayRewards(
        int streakDays,
        int earnedPoints,
        int expectedNextRewardPoints)
    {
        var user = Requester();
        user.CredibilityScore = 60 + earnedPoints;
        var completedCheckIn = new CredibilityCheckIn
        {
            CheckInId = Guid.NewGuid(),
            UserId = user.AppUserId,
            CheckInDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)),
            StreakDays = streakDays,
            RewardPoints = earnedPoints,
            CreatedAt = DateTime.UtcNow
        };
        var repository = new CredibilityRepositoryStub(
            null,
            user: user,
            completedCheckIn: completedCheckIn);
        var service = new CredibilityService(repository);

        var result = await service.CheckInAsync(user.AppUserId, "Customer");

        Assert.AreEqual(7, repository.LastRewardIntervalDays);
        Assert.AreEqual(7, repository.LastBaseRewardPoints);
        Assert.AreEqual(3, repository.LastMaximumStreakBonusPoints);
        Assert.AreEqual(100, repository.LastMaximumScore);
        Assert.AreEqual(earnedPoints, result.RewardPoints);
        Assert.AreEqual(expectedNextRewardPoints, result.NextRewardPoints);
        Assert.AreEqual(7, result.DaysUntilReward);
    }

    [TestMethod]
    [TestCategory("UT122-01")]
    public async Task UT122_01_CheckInAsync_RewardApplied_NotifiesLevelChange()
    {
        // Chức năng và mục đích: điểm danh hằng ngày phát thưởng và báo thay đổi cấp độ.
        // Arrange: Customer 49 điểm trước thưởng. Act: điểm danh nhận 1 điểm. Assert: dịch vụ cấp độ nhận 49 thành 50.
        var user = Requester();
        user.CredibilityScore = 50;
        var completedCheckIn = new CredibilityCheckIn
        {
            CheckInId = Guid.NewGuid(),
            UserId = user.AppUserId,
            CheckInDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)),
            StreakDays = 7,
            RewardPoints = 1,
            CreatedAt = DateTime.UtcNow
        };
        var levelChanges = new Mock<ICredibilityLevelChangeService>();
        var service = new CredibilityService(
            new CredibilityRepositoryStub(
                null,
                user: user,
                completedCheckIn: completedCheckIn),
            levelChangeService: levelChanges.Object);

        await service.CheckInAsync(user.AppUserId, "Customer");

        levelChanges.Verify(service => service.NotifyIfLevelChangedAsync(
            user.AppUserId,
            49,
            50,
            It.IsAny<CancellationToken>()), Times.Once);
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
        AppUser? user = null,
        CredibilityCheckIn? latestCheckIn = null,
        CredibilityCheckIn? completedCheckIn = null) : ICredibilityRepository
    {
        public PointRestoreRequest? CreatedRequest { get; private set; }
        public int? LastRestoredPoints { get; private set; }
        public string? LastHistoryReason { get; private set; }
        public Guid? LastRuleId { get; private set; }
        public string? LastIdempotencyKey { get; private set; }
        public string? LastUpdateReason { get; private set; }
        public int LastRestorePageNumber { get; private set; }
        public int LastRestorePageSize { get; private set; }
        public int? RestoreTotalCountOverride { get; init; }
        public int GetRestoreRequestCallCount { get; private set; }
        public string? LastListStaffRole { get; private set; }
        public string? LastReviewStaffRole { get; private set; }
        public string? RestoreRequestStaffRole { get; init; }
        public int ReviewCallCount { get; private set; }
        public int LastRewardIntervalDays { get; private set; }
        public int LastBaseRewardPoints { get; private set; }
        public int LastMaximumStreakBonusPoints { get; private set; }
        public int LastMaximumScore { get; private set; }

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
            string staffRole,
            CancellationToken cancellationToken = default)
        {
            LastListStaffRole = staffRole;
            LastRestorePageNumber = pageNumber;
            LastRestorePageSize = pageSize;
            var filtered = (restoreRequests ?? [])
                .Where(request => !requesterUserId.HasValue || request.RequesterUserId == requesterUserId.Value)
                .Where(request => string.IsNullOrWhiteSpace(status) || request.Status == status)
                .ToList();
            return Task.FromResult((filtered, RestoreTotalCountOverride ?? filtered.Count));
        }

        public Task<(List<(Guid UserId, string FullName, string Email, string Role, int RequestCount, int CredibilityCount)> Items, int TotalCount)> GetRestoreAccountsAsync(
            string staffRole, string? status, string? search, int pageNumber, int pageSize, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(
            Guid restoreRequestId,
            string staffRole,
            CancellationToken cancellationToken = default)
        {
            GetRestoreRequestCallCount++;
            return Task.FromResult((restoreRequests ?? []).FirstOrDefault(
                request => request.RestoreRequestId == restoreRequestId &&
                    (RestoreRequestStaffRole == null || RestoreRequestStaffRole == staffRole)));
        }

        public Task<PointRestoreRequest> ReviewRestoreRequestAsync(
            Guid restoreRequestId,
            Guid reviewerStaffId,
            string staffRole,
            string decision,
            int? restoredPoints,
            string reviewNote,
            string historyReason,
            DateTime reviewedAt,
            CancellationToken cancellationToken = default)
        {
            LastReviewStaffRole = staffRole;
            ReviewCallCount++;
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

        public Task<CredibilityCheckIn?> GetLatestCheckInAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(latestCheckIn);

        public Task<(CredibilityCheckIn CheckIn, int CredibilityScore)> CheckInAsync(
            Guid userId,
            DateOnly checkInDate,
            int rewardIntervalDays,
            int baseRewardPoints,
            int maximumStreakBonusPoints,
            int maximumScore,
            CancellationToken cancellationToken = default)
        {
            var account = user ?? throw new KeyNotFoundException();
            LastRewardIntervalDays = rewardIntervalDays;
            LastBaseRewardPoints = baseRewardPoints;
            LastMaximumStreakBonusPoints = maximumStreakBonusPoints;
            LastMaximumScore = maximumScore;
            var checkIn = completedCheckIn ?? new CredibilityCheckIn
            {
                CheckInId = Guid.NewGuid(),
                UserId = userId,
                CheckInDate = checkInDate,
                StreakDays = 1,
                RewardPoints = 0,
                CreatedAt = DateTime.UtcNow
            };
            return Task.FromResult((checkIn, account.CredibilityScore));
        }
    }
}
