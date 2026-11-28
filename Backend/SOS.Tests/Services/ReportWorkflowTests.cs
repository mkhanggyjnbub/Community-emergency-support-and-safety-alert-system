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
    public async Task Update_ValidForwardsPenaltySelectionAndReturnsActualDeduction()
    {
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
    [DataRow("checkpoint")]
    [DataRow("dangerous_route")]
    [DataRow("danger_zone")]
    [DataRow("comment")]
    public async Task Detail_MapsTargetAndMinimizesAccountData(string type)
    {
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
    public async Task Detail_UnavailableTargetRetainsReportAndReference()
    {
        var report = Report(); report.Checkpoint = null; Detail(report);
        var result = await Service().GetByIdAsync(_id, default);
        Assert.IsFalse(result.Target.IsAvailable);
        Assert.AreEqual(report.CheckpointId, result.Target.Id);
        Assert.AreEqual(_id, result.Report.ReportId);
    }

    [TestMethod]
    [DataRow("valid")]
    [DataRow("invalid")]
    public async Task Detail_TerminalReportsHaveNoNextStatuses(string status)
    {
        Detail(Report(status: status));
        Assert.IsEmpty((await Service().GetByIdAsync(_id, default)).AllowedNextStatuses);
    }

    [TestMethod]
    public async Task Detail_MissingOrEmptyIdRejected()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetByIdAsync(_id, default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetByIdAsync(Guid.Empty, default));
    }

    [TestMethod]
    public async Task Detail_ReadsCurrentAndLegacyHistoryWithoutInventingPreviousState()
    {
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
    [DataRow("pending", "valid", "  Confirmed  ")]
    [DataRow("pending", "invalid", "  Not supported  ")]
    [DataRow("reviewing", "valid", "  Confirmed  ")]
    [DataRow("reviewing", "invalid", "  Not supported  ")]
    public async Task Update_AllowedTransitionUsesObservedStateAndReturnsPersistedTime(string expected, string status, string? note)
    {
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
    [DataRow("pending", "reviewing")]
    [DataRow("reviewing", "pending")]
    [DataRow("reviewing", "reviewing")]
    [DataRow("valid", "reviewing")]
    [DataRow("invalid", "pending")]
    public async Task Update_InvalidTransitionOrReopeningRejected(string expected, string status)
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Service().UpdateStatusAsync(_id, _reviewer,
            new(status, expected, null, "Reason"), default));
        NoWrite();
    }

    [TestMethod]
    [DataRow("valid", null)]
    [DataRow("invalid", "   ")]
    public async Task Update_ConclusionRequiresNote(string status, string? note)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().UpdateStatusAsync(_id, _reviewer,
            new(status, "reviewing", null, note), default));
        NoWrite();
    }

    [TestMethod]
    public async Task Update_InvalidPayloadRejectedBeforePersistence()
    {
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
    [DataRow(ReportStatusWriteOutcome.Conflict)]
    [DataRow(ReportStatusWriteOutcome.NotFound)]
    public async Task Update_ConcurrentWriteOrMissingResultDoesNotClaimSuccess(ReportStatusWriteOutcome outcome)
    {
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
    public async Task LegacyCommentReview_RequiresSnapshotAndUsesSharedWorkflow()
    {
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
