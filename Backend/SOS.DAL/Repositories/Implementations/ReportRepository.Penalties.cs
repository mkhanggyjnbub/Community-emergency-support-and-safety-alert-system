using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Implementations;

public sealed partial class ReportRepository
{
    public async Task<ReportPenaltyContext?> GetPenaltyContextAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var subject = await SubjectRows().SingleOrDefaultAsync(r => r.ReportId == reportId, cancellationToken);
        if (subject is null) return null;
        var behavior = await RecordedBehaviorAsync(reportId, cancellationToken);
        var metadata = await _dbContext.SystemActivityLogs.AsNoTracking()
            .Where(l => l.EntityType == "report" && l.EntityId == reportId && l.ActionCode == "REPORT_STATUS_UPDATE" && l.Result == "success")
            .OrderByDescending(l => l.CreatedAt).Select(l => l.Metadata).FirstOrDefaultAsync(cancellationToken);
        ReportPenaltyData? penalty = null;
        if (metadata is not null)
        {
            using var json = JsonDocument.Parse(metadata);
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("deductedPoints", out var points) && points.TryGetInt32(out var deducted))
            {
                int? balance = root.TryGetProperty("balanceAfter", out var b) && b.ValueKind == JsonValueKind.Number && b.TryGetInt32(out var value) ? value : null;
                var already = root.TryGetProperty("alreadyApplied", out var a) && a.ValueKind == JsonValueKind.True;
                var skipped = root.TryGetProperty("skippedReason", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
                penalty = new(ReadGuid(root, "violationRecordId"), deducted, balance, already, skipped);
            }
        }
        return new(subject.AccountType == "user", behavior, penalty);
    }

    private async Task<Guid?> RecordedBehaviorAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var metadata = await _dbContext.SystemActivityLogs.AsNoTracking()
            .Where(l => l.EntityType == "report" && l.EntityId == reportId && l.ActionCode == "REPORT_CREATED" && l.Result == "success")
            .OrderByDescending(l => l.CreatedAt).Select(l => l.Metadata).FirstOrDefaultAsync(cancellationToken);
        if (metadata is null) return null;
        using var json = JsonDocument.Parse(metadata);
        return json.RootElement.ValueKind == JsonValueKind.Object ? ReadGuid(json.RootElement, "behaviorId") : null;
    }
    private static Guid? ReadGuid(JsonElement root, string name) => root.TryGetProperty(name, out var id)
        && id.ValueKind == JsonValueKind.String && id.TryGetGuid(out var value) ? value : null;

    public async Task<ReportStatusWriteResult> ConcludeValidAsync(Guid reportId, Guid reviewerStaffId,
        string expectedStatus, DateTime? expectedReviewedAt, string reviewNote, DateTime reviewedAt,
        Guid? behaviorId, Guid? penaltyId, int? expectedDeduction, CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var snapshot = await _dbContext.Reports.AsNoTracking().SingleOrDefaultAsync(r => r.ReportId == reportId, cancellationToken);
        if (snapshot is null) return new(ReportStatusWriteOutcome.NotFound);
        var target = ReportTarget(snapshot);
        await LockTargetReportsAsync(target.Type, target.Id, cancellationToken);
        var reports = await _dbContext.Reports.FromSqlInterpolated($"SELECT * FROM report WHERE report_id = {reportId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var report = reports.SingleOrDefault();
        if (report is null) return new(ReportStatusWriteOutcome.NotFound);
        if (expectedStatus != "reviewing" || report.Status != expectedStatus || report.ReviewedAt != expectedReviewedAt)
            return new(ReportStatusWriteOutcome.Conflict);
        var applied = await ApplyCredibilityAsync(report, reviewerStaffId, reviewNote, reviewedAt, behaviorId, penaltyId, expectedDeduction, cancellationToken);
        reviewedAt = new DateTime(reviewedAt.Ticks - reviewedAt.Ticks % 10, DateTimeKind.Utc);
        if (report.ReviewedAt is DateTime previous && reviewedAt <= previous) reviewedAt = previous.AddTicks(10);
        var previousStatus = report.Status;
        report.Status = "valid"; report.ReviewedByStaffId = reviewerStaffId; report.ReviewedAt = reviewedAt; report.ReviewNote = reviewNote;
        _dbContext.SystemActivityLogs.Add(new SystemActivityLog {
            ActivityLogId = Guid.CreateVersion7(), ActorStaffId = reviewerStaffId, ActionCode = "REPORT_STATUS_UPDATE",
            EntityType = "report", EntityId = reportId, Result = "success", CreatedAt = reviewedAt,
            Metadata = JsonSerializer.Serialize(new { previousStatus, status = "valid", reviewNote, selectedBehaviorId = behaviorId, selectedPenaltyId = penaltyId,
                violationRecordId = applied.ViolationRecordId, deductedPoints = applied.DeductedPoints,
                balanceAfter = applied.BalanceAfter, alreadyApplied = applied.AlreadyApplied, skippedReason = applied.SkippedReason })
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ReportStatusWriteOutcome.Updated, report, applied);
    }

    private async Task<ReportPenaltyData> ApplyCredibilityAsync(Report report, Guid? reviewerStaffId,
        string reviewNote, DateTime reviewedAt, Guid? behaviorId, Guid? penaltyId, int? expectedDeduction,
        CancellationToken cancellationToken)
    {
        var reportId = report.ReportId;
        var subject = await SubjectRows().SingleAsync(r => r.ReportId == reportId, cancellationToken);
        ReportPenaltyData applied;
        if (subject.AccountType != "user")
            applied = new(null, 0, null, false, "This target has no user credibility score.");
        else
        {
            if (!behaviorId.HasValue || !penaltyId.HasValue) throw new ArgumentException("Select a violation behavior and penalty before marking this report as Valid.");
            var recordedBehavior = await RecordedBehaviorAsync(reportId, cancellationToken);
            if (recordedBehavior.HasValue && recordedBehavior != behaviorId)
                throw new ArgumentException("The selected behavior must match the behavior recorded when this report was submitted.");
            var behavior = (await _dbContext.ViolationBehaviors.FromSqlInterpolated(
                $"SELECT * FROM violation_behavior WHERE behavior_id = {behaviorId.Value} FOR SHARE")
                .AsNoTracking().ToListAsync(cancellationToken)).SingleOrDefault();
            var penalty = (await _dbContext.Penalties.FromSqlInterpolated(
                $"SELECT * FROM penalty WHERE penalty_id = {penaltyId.Value} FOR SHARE")
                .AsNoTracking().ToListAsync(cancellationToken)).SingleOrDefault();
            if (behavior is null || !behavior.IsActive || penalty is null || !penalty.IsActive || penalty.BehaviorId != behavior.BehaviorId)
                throw new ArgumentException("The behavior or penalty is unavailable, or the penalty does not belong to this behavior. Refresh and select again.");
            if (expectedDeduction.HasValue && expectedDeduction != penalty.CredibilityDeduction)
                throw new ArgumentException("The penalty amount has changed. Refresh the penalty options and confirm again.");
            // All reports about the same content + behavior share one enforcement key.
            // A different SOS/comment/map object is a different occurrence.
            var targetType = report.CheckpointId.HasValue ? "checkpoint" : report.RouteId.HasValue ? "route"
                : report.ZoneId.HasValue ? "zone" : report.CommentId.HasValue ? "comment" : report.SosRequestId.HasValue ? "sos" : "report";
            var targetId = report.CheckpointId ?? report.RouteId ?? report.ZoneId ?? report.CommentId ?? report.SosRequestId ?? report.ReportId;
            var key = $"report-penalty:{subject.SubjectId:N}:{targetType}:{targetId:N}:{behaviorId.Value:N}";
            await _dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
            var existing = await _dbContext.CredibilityHistories.AsNoTracking().SingleOrDefaultAsync(h => h.IdempotencyKey == key, cancellationToken);
            if (existing is not null)
                applied = new(existing.ViolationRecordId, 0, null, true);
            else
            {
                var user = (await _dbContext.AppUsers.FromSqlInterpolated($"SELECT * FROM app_user WHERE app_user_id = {subject.SubjectId} FOR UPDATE")
                    .ToListAsync(cancellationToken)).SingleOrDefault() ?? throw new KeyNotFoundException("The reported user is unavailable.");
                var deduction = Math.Min(Math.Max(user.CredibilityScore, 0), penalty.CredibilityDeduction);
                if (deduction < 0) throw new ArgumentException("The selected penalty has an invalid credibility deduction.");
                user.CredibilityScore -= deduction; user.UpdatedAt = reviewedAt;
                var violation = new ViolationRecord {
                    ViolationRecordId = Guid.CreateVersion7(), UserId = user.AppUserId,
                    BehaviorId = behavior.BehaviorId, PenaltyId = penalty.PenaltyId, SourceReportId = reportId,
                    HandledByStaffId = reviewerStaffId, Status = "valid", AppliedCredibilityDeduction = deduction,
                    AppliedSuspensionMinutes = 0, Reason = reviewNote, CreatedAt = reviewedAt, ResolvedAt = reviewedAt
                };
                _dbContext.ViolationRecords.Add(violation);
                _dbContext.CredibilityHistories.Add(new CredibilityHistory {
                    HistoryId = Guid.CreateVersion7(), UserId = user.AppUserId, ViolationRecordId = violation.ViolationRecordId,
                    PointDelta = -deduction, BalanceAfter = user.CredibilityScore,
                    Reason = $"{behavior.BehaviorName}: {reviewNote}", IdempotencyKey = key, CreatedAt = reviewedAt
                });
                var sender = reviewerStaffId.HasValue
                    ? await _dbContext.Staff.SingleAsync(s => s.StaffId == reviewerStaffId.Value, cancellationToken) : null;
                _dbContext.Notifications.Add(new Notification {
                    NotificationId = Guid.CreateVersion7(), CreatedByStaffId = reviewerStaffId, CreatedByStaff = sender,
                    NotificationType = "report_penalty", Title = "Community standards violation",
                    Content = $"Your content violated our community standards: {behavior.BehaviorName}. Penalty: {deduction} credibility points deducted. Current credibility score: {user.CredibilityScore}.",
                    CreatedAt = reviewedAt, SentAt = reviewedAt, TargetType = "violation_record", TargetId = violation.ViolationRecordId,
                    NotificationRecipients = [new NotificationRecipient {
                        RecipientId = Guid.CreateVersion7(), AppUserId = user.AppUserId, DeliveryStatus = "pending"
                    }]
                });
                applied = new(violation.ViolationRecordId, deduction, user.CredibilityScore, false);
            }
        }
        return applied;
    }

    private Task LockTargetReportsAsync(string type, Guid id, CancellationToken cancellationToken) =>
        _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"report:target:{type}:{id:N}"}, 0))", cancellationToken);

    private static (string Type, Guid Id) ReportTarget(Report report) =>
        report.CheckpointId is Guid cp ? ("checkpoint", cp) : report.RouteId is Guid route ? ("dangerous_route", route)
        : report.ZoneId is Guid zone ? ("danger_zone", zone) : report.CommentId is Guid comment ? ("comment", comment)
        : report.SosRequestId is Guid sos ? ("sos", sos) : ("report", report.ReportId);
}
