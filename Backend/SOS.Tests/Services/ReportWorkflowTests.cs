using System.Text.Json;
using Moq;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ReportWorkflowTests
{
    private readonly Mock<IReportRepository> _reports = new();
    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _reviewer = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 11, 1, 1, 0, 0, DateTimeKind.Utc);
    private ReportService Service() => new(_reports.Object, Mock.Of<ICommentRepository>(),
        new FixedTime(_now), Mock.Of<IUserRepository>());

    [TestMethod]
    [TestCategory("UT301-01")]
    public async Task UT301_01_UpdateStatusAsync_ValidWithPenalty_ReturnsActualDeduction()
    {
        // Mục đích: xác minh ReviewReport_ValidWithPenalty_ReturnsActualDeduction khi report reviewing và lựa chọn behavior/penalty.
        // Arrange: report reviewing và lựa chọn behavior/penalty. Act: kết luận valid. Assert: trả số điểm trừ thực tế và không cập nhật status sai luồng.
        var behavior = Guid.NewGuid(); var penalty = Guid.NewGuid(); var violation = Guid.NewGuid();
        _reports.Setup(r => r.ConcludeValidAsync(_id, _reviewer, "reviewing", null, "Confirmed", _now,
            behavior, penalty, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportStatusWriteResult(ReportStatusWriteOutcome.Updated,
                new Report { ReportId = _id, Status = "valid", ReviewedAt = _now, ReviewedByStaffId = _reviewer },
                new ReportPenaltyData(violation, 5, 0, false)));
        var result = await Service().UpdateStatusAsync(_id, _reviewer,
            new("valid", "reviewing", null, "Confirmed", behavior, penalty, 20), default);
        Assert.AreEqual(5, result.Penalty!.DeductedPoints);
        Assert.AreEqual(0, result.Penalty.BalanceAfter);
        Assert.AreEqual(violation, result.Penalty.ViolationRecordId);
        _reports.Verify(r => r.UpdateStatusAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<DateTime?>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }
    private Report Report(string type = "checkpoint", string status = "pending")
    {
        var target = Guid.NewGuid();
        return new Report {
            ReportId = _id, ReporterUserId = Guid.NewGuid(), Reason = "Reason", Status = status,
            ReporterUser = new AppUser { FullName = "Reporter", Email = "hidden@example.test", PasswordHash = "hidden-hash" },
            CreatedAt = _now.AddHours(-1),
            CheckpointId = type == "checkpoint" ? target : null,
            Checkpoint = type == "checkpoint" ? new Checkpoint { CheckpointName = "Tên từ DB", Status = "archived", Description = "Description" } : null,
            RouteId = type == "dangerous_route" ? target : null,
            Route = type == "dangerous_route" ? new DangerousRoute { RouteName = "Route", Status = "approved" } : null,
            ZoneId = type == "danger_zone" ? target : null,
            Zone = type == "danger_zone" ? new DangerZone { ZoneName = "Zone", Status = "approved" } : null,
            CommentId = type == "comment" ? target : null,
            Comment = type == "comment" ? new Comment { Content = "Removed comment", Status = "deleted",
                AuthorUserId = Guid.NewGuid(), AuthorUser = new AppUser { FullName = "Author" }, RouteId = Guid.NewGuid() } : null
        };
    }

    private void Detail(Report report)
    {
        _reports.Setup(r => r.GetDetailAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(report);
        _reports.Setup(r => r.GetStatusHistoryAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<SystemActivityLog>());
    }

    [TestMethod]
    [DataRow("checkpoint", DisplayName = "UT295_06_GetByIdAsync_Detail_MapsTargetAndMinimizesAccountData")]
    [DataRow("dangerous_route", DisplayName = "UT295_07_GetByIdAsync_Detail_MapsTargetAndMinimizesAccountData")]
    [DataRow("danger_zone", DisplayName = "UT295_08_GetByIdAsync_Detail_MapsTargetAndMinimizesAccountData")]
    [DataRow("comment", DisplayName = "UT295_09_GetByIdAsync_Detail_MapsTargetAndMinimizesAccountData")]
    public async Task Detail_MapsTargetAndMinimizesAccountData(string type)
    {
        // Arrange: Chuẩn bị báo cáo có dữ liệu đối tượng.
        // Act: Gọi luồng ViewReportDetail qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả thông tin đối tượng và ẩn dữ liệu tài khoản nhạy cảm.
        Detail(Report(type));
        var result = await Service().GetByIdAsync(_id, default);
        Assert.AreEqual(type, result.Target.Type);
        Assert.IsTrue(result.Target.IsAvailable);
        CollectionAssert.AreEqual(new[] { "valid", "invalid" }, result.AllowedNextStatuses.ToArray());
        var json = JsonSerializer.Serialize(result);
        Assert.IsFalse(json.Contains("hidden@example.test"));
        Assert.IsFalse(json.Contains("hidden-hash"));
        if (type == "comment") {
            Assert.AreEqual("deleted", result.Target.Status);
            Assert.AreEqual("dangerous_route", result.Target.ParentType);
            Assert.AreEqual("Removed comment", result.Target.Content);
        }
        if (type == "checkpoint") Assert.AreEqual("Tên từ DB", result.Target.Name);
    }

    [TestMethod]
    [TestCategory("UT295-01")]
    public async Task UT295_01_GetByIdAsync_UnavailableTarget_RetainsReference()
    {
        // Mục đích: xác minh ViewReportDetail_UnavailableTarget_RetainsReference khi target đã không còn hiển thị.
        // Arrange: target đã không còn hiển thị. Act: xem chi tiết. Assert: giữ report và ID tham chiếu target.
        var report = Report(); report.Checkpoint = null; Detail(report);
        var result = await Service().GetByIdAsync(_id, default);
        Assert.IsFalse(result.Target.IsAvailable);
        Assert.AreEqual(report.CheckpointId, result.Target.Id);
        Assert.AreEqual(_id, result.Report.ReportId);
    }

    [TestMethod]
    [DataRow("valid", DisplayName = "UT295_04_GetByIdAsync_Detail_TerminalReportsHaveNoNextStatuses")]
    [DataRow("invalid", DisplayName = "UT295_05_GetByIdAsync_Detail_TerminalReportsHaveNoNextStatuses")]
    public async Task Detail_TerminalReportsHaveNoNextStatuses(string status)
    {
        // Arrange: Chuẩn bị báo cáo đã kết luận.
        // Act: Gọi luồng ViewReportDetail qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống không trả trạng thái có thể chuyển tiếp.
        Detail(Report(status: status));
        Assert.IsEmpty((await Service().GetByIdAsync(_id, default)).AllowedNextStatuses);
    }

    [TestMethod]
    [TestCategory("UT295-02")]
    public async Task UT295_02_GetByIdAsync_MissingOrEmptyId_RejectsLookup()
    {
        // Mục đích: xác minh ViewReportDetail_MissingOrEmptyId_RejectsLookup khi report không tồn tại hoặc ID rỗng.
        // Arrange: report không tồn tại hoặc ID rỗng. Act: xem chi tiết. Assert: báo không tìm thấy hoặc đầu vào sai.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetByIdAsync(_id, default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetByIdAsync(Guid.Empty, default));
    }

    [TestMethod]
    [TestCategory("UT295-03")]
    public async Task UT295_03_GetByIdAsync_CurrentAndLegacyHistory_PreservesFacts()
    {
        // Mục đích: xác minh ViewReportDetail_CurrentAndLegacyHistory_PreservesFacts khi lịch sử mới và cũ cùng tồn tại.
        // Arrange: lịch sử mới và cũ cùng tồn tại. Act: xem chi tiết. Assert: giữ trạng thái cũ khi có và không tự bịa khi thiếu.
        Detail(Report(status: "valid"));
        _reports.Setup(r => r.GetStatusHistoryAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] {
                new SystemActivityLog { ActivityLogId = Guid.NewGuid(), ActorStaffId = _reviewer,
                    CreatedAt = _now, Metadata = "{\"previousStatus\":\"reviewing\",\"status\":\"valid\",\"reviewNote\":\"Confirmed\"}" },
                new SystemActivityLog { ActivityLogId = Guid.NewGuid(), ActorStaffId = _reviewer,
                    CreatedAt = _now.AddMinutes(-1), Metadata = "{\"status\":\"invalid\",\"reviewNote\":\"Legacy\"}" }
            });
        var result = await Service().GetByIdAsync(_id, default);
        Assert.HasCount(2, result.History);
        Assert.AreEqual("reviewing", result.History[0].PreviousStatus);
        Assert.AreEqual("Confirmed", result.History[0].ReviewNote);
        Assert.IsNull(result.History[1].PreviousStatus);
        Assert.AreEqual("invalid", result.History[1].Status);
    }

    [TestMethod]
    [DataRow("pending", "valid", "  Confirmed  ", DisplayName = "UT301_07_UpdateStatusAsync_Update_AllowedTransitionUsesObservedStateAndReturnsPersistedTime")]
    [DataRow("pending", "invalid", "  Not supported  ", DisplayName = "UT301_08_UpdateStatusAsync_Update_AllowedTransitionUsesObservedStateAndReturnsPersistedTime")]
    [DataRow("reviewing", "valid", "  Confirmed  ", DisplayName = "UT301_09_UpdateStatusAsync_Update_AllowedTransitionUsesObservedStateAndReturnsPersistedTime")]
    [DataRow("reviewing", "invalid", "  Not supported  ", DisplayName = "UT301_10_UpdateStatusAsync_Update_AllowedTransitionUsesObservedStateAndReturnsPersistedTime")]
    public async Task Update_AllowedTransitionUsesObservedStateAndReturnsPersistedTime(string expected, string status, string? note)
    {
        // Arrange: Chuẩn bị báo cáo chờ hoặc đang duyệt và có ghi chú.
        // Act: Gọi luồng ReviewReportStatus qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả trạng thái, ghi chú sạch, người duyệt và giờ đã lưu.
        DateTime? seenAt = expected == "pending" ? null : _now.AddMinutes(-1);
        var persistedAt = _now.AddTicks(10);
        _reports.Setup(r => r.UpdateStatusAsync(_id, _reviewer, expected, seenAt, status, note == null ? null : note.Trim(),
                _now, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportStatusWriteResult(ReportStatusWriteOutcome.Updated,
                new Report { ReportId = _id, Status = status, ReviewedAt = persistedAt,
                    ReviewedByStaffId = _reviewer, ReviewNote = note?.Trim() }));
        if (status == "valid")
            _reports.Setup(r => r.ConcludeValidAsync(_id, _reviewer, expected, seenAt, note!.Trim(), _now, null, null, null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ReportStatusWriteResult(ReportStatusWriteOutcome.Updated,
                    new Report { ReportId = _id, Status = status, ReviewedAt = persistedAt, ReviewedByStaffId = _reviewer, ReviewNote = note!.Trim() }));
        var result = await Service().UpdateStatusAsync(_id, _reviewer, new(status, expected, seenAt, note), default);
        Assert.AreEqual(status, result.Status);
        Assert.AreEqual(note?.Trim(), result.ReviewNote);
        Assert.AreEqual(_reviewer, result.ReviewedByStaffId);
        Assert.AreEqual(persistedAt, result.ReviewedAt);
    }

    [TestMethod]
    [DataRow("pending", "reviewing", DisplayName = "UT301_02_UpdateStatusAsync_Update_InvalidTransitionOrReopeningRejected")]
    [DataRow("reviewing", "pending", DisplayName = "UT301_03_UpdateStatusAsync_Update_InvalidTransitionOrReopeningRejected")]
    [DataRow("reviewing", "reviewing", DisplayName = "UT301_04_UpdateStatusAsync_Update_InvalidTransitionOrReopeningRejected")]
    [DataRow("valid", "reviewing", DisplayName = "UT301_05_UpdateStatusAsync_Update_InvalidTransitionOrReopeningRejected")]
    [DataRow("invalid", "pending", DisplayName = "UT301_06_UpdateStatusAsync_Update_InvalidTransitionOrReopeningRejected")]
    public async Task Update_InvalidTransitionOrReopeningRejected(string expected, string status)
    {
        // Arrange: Chuẩn bị yêu cầu chuyển trạng thái sai hoặc mở lại báo cáo.
        // Act: Gọi luồng ReviewReportStatus qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả lỗi xung đột trước khi ghi.
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateStatusAsync(_id, _reviewer,
            new(status, expected, null, "Reason"), default));
        NoWrite();
    }

    [TestMethod]
    [DataRow("valid", null, DisplayName = "UT301_14_UpdateStatusAsync_Update_ConclusionRequiresNote")]
    [DataRow("invalid", "   ", DisplayName = "UT301_15_UpdateStatusAsync_Update_ConclusionRequiresNote")]
    public async Task Update_ConclusionRequiresNote(string status, string? note)
    {
        // Arrange: Chuẩn bị yêu cầu kết luận thiếu ghi chú.
        // Act: Gọi luồng ReviewReportStatus qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả lỗi dữ liệu và không ghi trạng thái.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().UpdateStatusAsync(_id, _reviewer,
            new(status, "reviewing", null, note), default));
        NoWrite();
    }

    [TestMethod]
    [TestCategory("UT301-11")]
    public async Task UT301_11_UpdateStatusAsync_Update_InvalidPayloadRejectedBeforePersistence()
    {
        // Arrange: Chuẩn bị trạng thái, ghi chú, dấu thời gian hoặc mã định danh sai.
        // Act: Gọi luồng ReviewReportStatus qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả lỗi đầu vào trước khi ghi.
        var service = Service();
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateStatusAsync(_id, _reviewer,
            new("resolved", "reviewing", null, "Reason"), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateStatusAsync(_id, _reviewer,
            new("reviewing", "pending", null, new string('x', 1001)), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateStatusAsync(_id, _reviewer,
            new("valid", "reviewing", DateTime.SpecifyKind(_now, DateTimeKind.Unspecified), "Reason"), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateStatusAsync(Guid.Empty, _reviewer,
            new("invalid", "pending", ReviewNote: "Reason"), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UpdateStatusAsync(_id, Guid.Empty,
            new("invalid", "pending", ReviewNote: "Reason"), default));
        NoWrite();
    }

    [TestMethod]
    [DataRow(ReportStatusWriteOutcome.Conflict, DisplayName = "UT301_12_UpdateStatusAsync_Update_ConcurrentWriteOrMissingResultDoesNotClaimSuccess")]
    [DataRow(ReportStatusWriteOutcome.NotFound, DisplayName = "UT301_13_UpdateStatusAsync_Update_ConcurrentWriteOrMissingResultDoesNotClaimSuccess")]
    public async Task Update_ConcurrentWriteOrMissingResultDoesNotClaimSuccess(ReportStatusWriteOutcome outcome)
    {
        // Arrange: Chuẩn bị kho dữ liệu báo trùng phiên ghi hoặc thiếu báo cáo.
        // Act: Gọi luồng ReviewReportStatus qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả đúng lỗi xung đột hoặc không tìm thấy.
        _reports.Setup(r => r.UpdateStatusAsync(_id, _reviewer, "pending", null, "invalid", "Reason",
            _now, It.IsAny<CancellationToken>())).ReturnsAsync(new ReportStatusWriteResult(outcome));
        if (outcome == ReportStatusWriteOutcome.Conflict)
            await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateStatusAsync(_id, _reviewer,
                new("invalid", "pending", ReviewNote: "Reason"), default));
        else
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().UpdateStatusAsync(_id, _reviewer,
                new("invalid", "pending", ReviewNote: "Reason"), default));
    }

    [TestMethod]
    [TestCategory("UT300-01")]
    public async Task UT300_01_ReviewCommentReportAsync_LegacyCommentReview_RequiresSnapshotAndUsesSharedWorkflow()
    {
        // Arrange: Chuẩn bị yêu cầu duyệt bình luận thiếu hoặc sai trạng thái lúc đọc.
        // Act: Gọi luồng ReviewReportStatus qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối mà không ghi trạng thái.
        Detail(Report("comment"));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().ReviewCommentReportAsync(_id, _reviewer,
            new("valid", "Reason"), default));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().ReviewCommentReportAsync(_id, _reviewer,
            new("valid", "Reason", "valid"), default));
        NoWrite();
    }

    private void NoWrite() => _reports.Verify(r => r.UpdateStatusAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
        It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<DateTime>(),
        It.IsAny<CancellationToken>()), Times.Never);

    private sealed class FixedTime(DateTime now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(now);
    }
}
