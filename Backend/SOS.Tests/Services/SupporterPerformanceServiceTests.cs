using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.SupporterPerformance;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterPerformanceServiceTests
{
    [TestMethod]
    [TestCategory("UT334-06")]
    public async Task UT334_06_GetPerformanceAsync_DemotedOwner_ReturnsReasonAndTransition()
    {
        // Arrange: Supporter từng bị hạ vai trò, sự kiện có lý do và thời điểm rõ ràng.
        var repository = DemotedSupporterWithHistory();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: chủ tài khoản xem hiệu suất kèm lịch sử vòng đời.
        var result = await service.GetPerformanceAsync(repository.User.AppUserId, "Customer", null);

        // Assert: chuyển trạng thái và lý do hạ vai trò có trong lịch sử trả về.
        Assert.IsNotNull(result.Lifecycle);
        Assert.HasCount(1, result.Lifecycle.Events);
        Assert.AreEqual("automatic_demotion", result.Lifecycle.Events[0].EventType);
        Assert.AreEqual("Customer", result.Lifecycle.Events[0].ToUserType);
        Assert.AreEqual("Low support points", result.Lifecycle.LastDemotionReason);
        Assert.AreEqual(1, result.Lifecycle.DemotionCount);
    }

    [TestMethod]
    [TestCategory("UT334-07")]
    public async Task UT334_07_GetPerformanceAsync_DemotedOwner_CannotReceiveRescueDuringCooldown()
    {
        // Arrange: tài khoản đã bị hạ vai trò sau khi điểm hỗ trợ xuống thấp.
        var repository = DemotedSupporterWithHistory();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: chủ tài khoản xem điều kiện tham gia cứu hộ hiện tại.
        var result = await service.GetPerformanceAsync(repository.User.AppUserId, "Customer", null);

        // Assert: trạng thái demoted khóa nhiệm vụ mới và yêu cầu khôi phục trong thời gian chờ.
        Assert.IsNotNull(result.Lifecycle);
        Assert.AreEqual("Demoted", result.Lifecycle.StatusLabel);
        Assert.IsFalse(result.Lifecycle.CanReceiveNewRescue);
        Assert.IsFalse(result.Lifecycle.CanRequestReinstatement);
        Assert.IsNotNull(result.Lifecycle.CooldownUntil);
    }

    private static Stub DemotedSupporterWithHistory()
    {
        var repository = new Stub();
        repository.User.UserType = "Customer";
        repository.User.SupporterStatus = "demoted";
        repository.User.CredibilityScore = 85;
        var occurredAt = DateTime.UtcNow.AddDays(-1);
        repository.User.SupporterPerformance!.LifecycleData = SupporterLifecycleJson.Append(null,
            new SupporterLifecycleEvent(Guid.NewGuid(), "automatic_demotion", "Supporter", "active",
                "Customer", "demoted", 29, 85, null, null, null, "LOW_SUPPORT_POINTS",
                "Low support points", null, occurredAt, "test:demotion"), occurredAt);
        return repository;
    }

    /// <summary>UT162-01 - Dispatcher xem hiệu suất Supporter; trả đủ điểm và chỉ số nhiệm vụ (Normal).</summary>
    [TestMethod]
    [TestCategory("UT334-01")]
    public async Task UT334_01_GetPerformanceAsync_Dispatcher_ReturnsCompleteMetrics()
    {
        // Arrange: Repository có 40 điểm và 5 nhiệm vụ cho Supporter.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        // Act: Dispatcher xem hiệu suất của Supporter.
        var result = await service.GetPerformanceAsync(Guid.NewGuid(), "Dispatcher", repository.User.AppUserId);
        // Assert: Điểm, số nhiệm vụ và tỷ lệ thành công đều được trả về.
        Assert.AreEqual(40, result.SupportPoints);
        Assert.AreEqual(5, result.AssignedTasks);
        Assert.AreEqual(75m, result.SuccessRate);
    }

    [TestMethod]
    [TestCategory("UT334-08")]
    [TestCategory("BR268-01")]
    public async Task UT334_08_GetPerformanceAsync_ActiveAssignmentsExcludedFromSuccessRate()
    {
        // Thiết kế nghiệm thu UTD-22.04-02: bốn nhiệm vụ đang mở không nằm trong mẫu số.
        var repository = new Stub { TaskMetrics = (10, 3, 1, 2, null) };
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        var result = await service.GetPerformanceAsync(Guid.NewGuid(), "Dispatcher", repository.User.AppUserId);

        Assert.AreEqual(10, result.AssignedTasks);
        Assert.AreEqual(3, result.CompletedTasks);
        Assert.AreEqual(1, result.CancelledTasks);
        Assert.AreEqual(2, result.DeclinedTasks);
        Assert.AreEqual(50m, result.SuccessRate);
    }

    /// <summary>UT162-05 - MapModerator xem hiệu suất; không lộ điểm hỗ trợ (Normal).</summary>
    [TestMethod]
    [TestCategory("UT334-03")]
    public async Task UT334_03_GetPerformanceAsync_MapModerator_HidesSupportPoints()
    {
        // Arrange: Repository có điểm hỗ trợ nhưng vai trò xem là MapModerator.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        // Act: Đọc hiệu suất Supporter bằng vai trò MapModerator.
        var result = await service.GetPerformanceAsync(Guid.NewGuid(), "MapModerator", repository.User.AppUserId);
        // Assert: Giữ chỉ số nhiệm vụ nhưng ẩn số điểm hỗ trợ.
        Assert.IsNull(result.SupportPoints);
        Assert.AreEqual(5, result.AssignedTasks);
    }

    /// <summary>UT162-06 - Customer có quan hệ hỗ trợ xem chỉ số công khai, không thấy điểm (Normal).</summary>
    [TestMethod]
    [TestCategory("UT334-04")]
    public async Task UT334_04_GetPerformanceAsync_RelatedCustomer_ReturnsPublicMetrics()
    {
        // Arrange: Customer có quan hệ hỗ trợ hợp lệ với Supporter.
        var repository = new Stub { HasCustomerSupportRelationship = true };
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Customer xem hiệu suất của Supporter liên quan.
        var result = await service.GetPerformanceAsync(
            Guid.NewGuid(), "Customer", repository.User.AppUserId);

        // Assert: Chỉ số công khai có mặt, điểm hỗ trợ vẫn được che.
        Assert.IsNull(result.SupportPoints);
        Assert.AreEqual(5, result.AssignedTasks);
    }

    /// <summary>UT162-02 - Customer không có quan hệ hỗ trợ bị từ chối xem hiệu suất (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT334-02")]
    public async Task UT334_02_GetPerformanceAsync_UnrelatedCustomer_RejectsAccess()
    {
        // Arrange: Customer không có quan hệ hỗ trợ với đích.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Customer yêu cầu dữ liệu hiệu suất của Supporter khác.
        // Assert: Dịch vụ từ chối bằng UnauthorizedAccessException.
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetPerformanceAsync(Guid.NewGuid(), "Customer", repository.User.AppUserId));
    }

    /// <summary>UT162-07 - Đích không phải Supporter bị từ chối khi xem hiệu suất (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT334-05")]
    public async Task UT334_05_GetPerformanceAsync_NonSupporterTarget_RejectsRequest()
    {
        // Arrange: Đích được đánh dấu là Customer, không phải Supporter.
        var repository = new Stub();
        repository.User.UserType = "Customer";
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Đọc hiệu suất theo đích không hợp lệ.
        // Assert: Dịch vụ ném InvalidOperationException.
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.GetPerformanceAsync(repository.User.AppUserId, "Customer", null));
    }

    /// <summary>UT162-08 - Dispatcher không được chỉnh điểm hỗ trợ thủ công (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT339-01")]
    public async Task UT339_01_UpdatePointsAsync_Dispatcher_RejectsAccess()
    {
        // Arrange: Dispatcher gửi yêu cầu tăng 10 điểm thủ công.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        // Act: Gọi cập nhật điểm bằng vai trò Dispatcher.
        // Assert: Quyền cập nhật bị từ chối.
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => service.UpdatePointsAsync(
            Guid.NewGuid(), "Dispatcher", new(repository.User.AppUserId, 10, "Manual correction", "key")));
    }

    /// <summary>UT162-03 - Supporter xin phục hồi điểm bị trừ của mình; tạo yêu cầu pending (Normal).</summary>
    [TestMethod]
    [TestCategory("UT332-01")]
    public async Task UT332_01_CreateRestoreRequestAsync_OwnDeduction_CreatesPendingRequest()
    {
        // Arrange: Supporter có lịch sử bị trừ 10 điểm thuộc chính mình.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        // Act: Gửi yêu cầu phục hồi cho lịch sử điểm đó.
        var result = await service.CreateRestoreRequestAsync(
            repository.User.AppUserId,
            "Supporter",
            new(repository.History.SupportPointHistoryId, "This deduction should be reviewed."));
        // Assert: Yêu cầu pending được lưu và không gắn lịch sử uy tín.
        Assert.AreEqual("pending", result.Status);
        Assert.IsNotNull(repository.CreatedRequest);
        Assert.IsNull(repository.CreatedRequest.CredibilityHistoryId);
    }

    /// <summary>UT162-09 - Tài khoản bị demote vẫn xin phục hồi điểm, vai trò giữ nguyên (Normal).</summary>
    [TestMethod]
    [TestCategory("UT332-02")]
    public async Task UT332_02_CreateRestoreRequestAsync_DemotedCustomer_PreservesRole()
    {
        // Arrange: Supporter cũ đã bị chuyển về Customer với trạng thái demoted.
        var repository = new Stub();
        repository.User.UserType = "Customer";
        repository.User.SupporterStatus = "demoted";
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Chủ lịch sử điểm yêu cầu xét lại khoản bị trừ.
        var result = await service.CreateRestoreRequestAsync(
            repository.User.AppUserId,
            "Customer",
            new(repository.History.SupportPointHistoryId, "Please review this deduction."));

        // Assert: Yêu cầu được nhận nhưng vai trò và trạng thái không đổi.
        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("Customer", repository.User.UserType);
        Assert.AreEqual("demoted", repository.User.SupporterStatus);
    }

    /// <summary>UT162-10 - Customer bị demote vẫn xem được điểm hỗ trợ của chính mình (Normal).</summary>
    [TestMethod]
    [TestCategory("UT337-01")]
    public async Task UT337_01_GetSupportPointsAsync_DemotedCustomer_ReturnsOwnPoints()
    {
        // Arrange: Tài khoản Customer đã bị demote vẫn còn lịch sử hỗ trợ.
        var repository = DemotedRepository();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Đọc điểm hỗ trợ của chính tài khoản.
        var points = await service.GetSupportPointsAsync(
            repository.User.AppUserId, "Customer", null);

        // Assert: Dịch vụ trả đúng 40 điểm còn lại.
        Assert.AreEqual(40, points.SupportPoints);
    }

    /// <summary>UT162-11 - Customer bị demote vẫn xem được lịch sử điểm của chính mình (Normal).</summary>
    [TestMethod]
    [TestCategory("UT333-01")]
    public async Task UT333_01_GetHistoryAsync_DemotedCustomer_ReturnsOwnHistory()
    {
        // Arrange: Tài khoản Customer bị demote có một dòng lịch sử điểm.
        var repository = DemotedRepository();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Đọc trang đầu của lịch sử điểm của chính tài khoản.
        var history = await service.GetHistoryAsync(
            repository.User.AppUserId, "Customer", null, 1, 10);

        // Assert: Tổng lịch sử là một mục.
        Assert.AreEqual(1, history.TotalItems);
    }

    private static Stub DemotedRepository()
    {
        var repository = new Stub();
        repository.User.UserType = "Customer";
        repository.User.SupporterStatus = "demoted";
        return repository;
    }

    /// <summary>UT162-12 - Administrator liệt kê yêu cầu phục hồi điểm hỗ trợ pending (Normal).</summary>
    [TestMethod]
    [TestCategory("UT336-01")]
    public async Task UT336_01_GetRestoreRequestsAsync_Administrator_ReturnsRequests()
    {
        // Arrange: Repository có một yêu cầu phục hồi pending và khoản trừ 10 điểm.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Administrator lọc danh sách yêu cầu pending.
        var result = await service.GetRestoreRequestsAsync(
            "Administrator",
            new(Status: "pending"));

        // Assert: Danh sách chứa đúng yêu cầu và số điểm đã trừ.
        Assert.AreEqual(1, result.TotalItems);
        Assert.AreEqual(repository.RestoreRequest.RestoreRequestId, result.Items[0].RestoreRequestId);
        Assert.AreEqual(10, result.Items[0].DeductedPoints);
    }

    /// <summary>UT162-13 - Supporter không được xem chi tiết yêu cầu qua API quản trị (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT335-01")]
    public async Task UT335_01_GetRestoreRequestByIdAsync_Supporter_RejectsAccess()
    {
        // Arrange: Supporter biết ID yêu cầu nhưng không có quyền xem API quản trị.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Truy vấn chi tiết yêu cầu theo ID.
        // Assert: Dịch vụ từ chối truy cập.
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.GetRestoreRequestByIdAsync(
                "Supporter",
                repository.RestoreRequest.RestoreRequestId));
    }

    /// <summary>UT162-04 - Administrator duyệt phục hồi 8 điểm, lưu người duyệt (Normal).</summary>
    [TestMethod]
    [TestCategory("UT338-01")]
    public async Task UT338_01_ReviewRestoreRequestAsync_Approve_RecordsReviewerAndPoints()
    {
        // Arrange: Yêu cầu pending có khoản trừ 10 điểm và người duyệt Administrator.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);
        var reviewerId = Guid.NewGuid();

        // Act: Duyệt hoàn lại 8 điểm.
        var result = await service.ReviewRestoreRequestAsync(
            reviewerId,
            "Administrator",
            repository.RestoreRequest.RestoreRequestId,
            new("approved", 8, "The deduction was applied incorrectly."));

        // Assert: Trạng thái, điểm hoàn và người duyệt được lưu đúng.
        Assert.AreEqual("approved", result.Status);
        Assert.AreEqual(8, result.RestoredPoints);
        Assert.AreEqual(reviewerId, result.ReviewedByStaffId);
    }

    /// <summary>UT162-14 - Số điểm hoàn lớn hơn 10 điểm đã trừ phải bị từ chối (Boundary).</summary>
    [TestMethod]
    [TestCategory("UT338-02")]
    public async Task UT338_02_ReviewRestoreRequestAsync_ExcessivePoints_RejectsApproval()
    {
        // Arrange: Khoản trừ gốc là 10 điểm, yêu cầu hoàn 11 điểm.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Administrator gửi quyết định duyệt với số điểm vượt mức.
        // Assert: Dịch vụ từ chối đầu vào.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(),
                "Administrator",
                repository.RestoreRequest.RestoreRequestId,
                new("approved", 11, "Restore request was reviewed carefully.")));
    }

    /// <summary>UT162-15 - Quyết định từ chối không được kèm điểm hoàn (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT338-03")]
    public async Task UT338_03_ReviewRestoreRequestAsync_RejectionWithPoints_RejectsInput()
    {
        // Arrange: Quyết định rejected vẫn gắn một điểm hoàn.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Administrator gửi quyết định từ chối có điểm hoàn.
        // Assert: Dịch vụ phát hiện cặp dữ liệu mâu thuẫn.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.ReviewRestoreRequestAsync(
                Guid.NewGuid(),
                "Administrator",
                repository.RestoreRequest.RestoreRequestId,
                new("rejected", 1, "The original deduction remains valid.")));
    }

    /// <summary>UT162-16 - Từ chối yêu cầu hợp lệ để điểm hoàn null và lưu thời điểm duyệt (Normal).</summary>
    [TestMethod]
    [TestCategory("UT338-04")]
    public async Task UT338_04_ReviewRestoreRequestAsync_Reject_LeavesPointsNull()
    {
        // Arrange: Yêu cầu pending được từ chối với điểm hoàn null.
        var repository = new Stub();
        var service = new SupporterPerformanceService(repository, TimeProvider.System);

        // Act: Administrator thực hiện quyết định từ chối hợp lệ.
        var result = await service.ReviewRestoreRequestAsync(
            Guid.NewGuid(),
            "Administrator",
            repository.RestoreRequest.RestoreRequestId,
            new("rejected", null, "The original deduction remains valid."));

        // Assert: Không hoàn điểm, thời điểm duyệt được ghi nhận.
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
        public (int Assigned, int Completed, int Cancelled, int Declined, decimal? AverageResponseSeconds)
            TaskMetrics { get; init; } = (5, 3, 1, 0, 90);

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
        public Task<(int Assigned, int Completed, int Cancelled, int Declined, decimal? AverageResponseSeconds)> GetTaskMetricsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(TaskMetrics);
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
