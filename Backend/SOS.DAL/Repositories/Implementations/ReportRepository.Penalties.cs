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
                penalty = new(ReadGuid(root, "violationRecordId"), deducted, balance, already, skipped,
                    ReadInt(root, "supportDeductedPoints") ?? 0, ReadInt(root, "supportBalanceAfter"), ReadInt(root, "suspensionMinutes") ?? 0,
                    root.TryGetProperty("permanentSuspension", out var permanent) && permanent.ValueKind == JsonValueKind.True,
                    root.TryGetProperty("suspendedUntil", out var until) && until.ValueKind == JsonValueKind.String && until.TryGetDateTime(out var end) ? end : null);
            }
        }
        if (penalty?.ViolationRecordId is { } id)
        {
            var decision = await PenaltyAppealRepository.WithAppeals(_dbContext.ViolationRecords.AsNoTracking())
                .SingleOrDefaultAsync(record => record.ViolationRecordId == id, cancellationToken);
            if (decision?.AppealDeadline is not null)
            {
                var start = decision.AccountSuspensionFrom;
                penalty = penalty with
                {
                    SuspendedFrom = start,
                    SuspendedUntil = decision.AppliedPermanentSuspension ? null : start?.AddMinutes(decision.AppliedSuspensionMinutes),
                    AppealDeadline = decision.AppealDeadline,
                    AppealStatus = decision.AppealDecision ?? (decision.AppealSubmittedAt.HasValue ? "pending" : null)
                };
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
    private static int? ReadInt(JsonElement root, string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;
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
        if (expectedStatus is not ("pending" or "reviewing") || report.Status != expectedStatus || report.ReviewedAt != expectedReviewedAt)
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
                supportDeductedPoints = applied.SupportDeductedPoints, supportBalanceAfter = applied.SupportBalanceAfter,
                suspensionMinutes = applied.SuspensionMinutes, permanentSuspension = applied.PermanentSuspension, suspendedUntil = applied.SuspendedUntil,
                balanceAfter = applied.BalanceAfter, alreadyApplied = applied.AlreadyApplied, skippedReason = applied.SkippedReason })
        });
        await HideReportedContentAsync(target.Type, target.Id, reviewedAt, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ReportStatusWriteOutcome.Updated, report, applied);
    }

    private async Task HideReportedContentAsync(string targetType, Guid targetId, DateTime now, CancellationToken cancellationToken)
    {
        // Account and SOS reports do not change public content visibility.
        if (targetType == "checkpoint")
            await _dbContext.Checkpoints.Where(c => c.CheckpointId == targetId && c.Status == "approved").ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, "archived").SetProperty(c => c.UpdatedAt, now), cancellationToken);
        else if (targetType == "dangerous_route")
            await _dbContext.DangerousRoutes.Where(c => c.RouteId == targetId && c.Status == "approved").ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, "archived").SetProperty(c => c.UpdatedAt, now), cancellationToken);
        else if (targetType == "danger_zone")
            await _dbContext.DangerZones.Where(c => c.ZoneId == targetId && c.Status == "approved").ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, "archived").SetProperty(c => c.UpdatedAt, now), cancellationToken);
        else if (targetType == "comment")
            await _dbContext.Comments.Where(c => c.CommentId == targetId && c.Status == "published").ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, "hidden").SetProperty(c => c.UpdatedAt, now), cancellationToken);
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
            var existing = await _dbContext.CredibilityHistories.AsNoTracking().SingleOrDefaultAsync(h => h.IdempotencyKey == key ||
                    h.IdempotencyKey == ViolationRecord.AppealAnchorPrefix + key ||
                    h.IdempotencyKey == ViolationRecord.SupporterAppealAnchorPrefix + key, cancellationToken);
            if (existing is not null)
                applied = new(existing.ViolationRecordId, 0, null, true);
            else
            {
                var user = (await _dbContext.AppUsers.FromSqlInterpolated($"SELECT * FROM app_user WHERE app_user_id = {subject.SubjectId} FOR UPDATE")
                    .ToListAsync(cancellationToken)).SingleOrDefault() ?? throw new KeyNotFoundException("The reported user is unavailable.");
                penalty.Behavior = behavior;
                var violation = await PenaltyApplication.ApplyAsync(_dbContext, user, penalty, reviewerStaffId, reportId,
                    $"{behavior.BehaviorName}: {reviewNote}", key, reviewedAt, cancellationToken);
                var deduction = violation.AppliedCredibilityDeduction;
                int? supportBalance = null;
                if (penalty.SupportPointDeduction > 0)
                    supportBalance = (await _dbContext.SupporterPerformances.SingleAsync(p => p.SupporterUserId == user.AppUserId, cancellationToken)).CurrentSupportPoints;
                var consequences = new List<string>();
                if (penalty.CredibilityDeduction > 0) consequences.Add($"{deduction} credibility points deducted; balance: {user.CredibilityScore}");
                if (penalty.SupportPointDeduction > 0) consequences.Add($"{violation.AppliedSupportPointDeduction} Supporter points deducted; balance: {supportBalance}");
                var starts = violation.AccountSuspensionFrom;
                var ends = starts?.AddMinutes(violation.AppliedSuspensionMinutes);
                if (violation.AppliedPermanentSuspension) ends = null;
                if (starts.HasValue) consequences.Add($"account suspension scheduled from {starts:O}" +
                    (ends.HasValue ? $" through {ends:O}" : " (permanent)"));
                if (violation.SupporterSuspensionUntil is { } supporterEnd)
                    consequences.Add($"Supporter privileges suspended until {supporterEnd:O}");
                consequences.Add($"appeal before {violation.AppealDeadline:O}");
                var sender = reviewerStaffId.HasValue
                    ? await _dbContext.Staff.SingleAsync(s => s.StaffId == reviewerStaffId.Value, cancellationToken) : null;
                var notice = new Notification {
                    NotificationId = Guid.CreateVersion7(), CreatedByStaffId = reviewerStaffId, CreatedByStaff = sender,
                    NotificationType = "penalty_decision_issued", Title = "Community standards violation",
                    Content = $"A reviewed report confirmed a violation: {behavior.BehaviorName}. Consequences: {string.Join("; ", consequences)}. Reason: {reviewNote}",
                    CreatedAt = reviewedAt, SentAt = reviewedAt, TargetType = "violation_record", TargetId = violation.ViolationRecordId,
                    NotificationRecipients = [new NotificationRecipient {
                        RecipientId = Guid.CreateVersion7(), AppUserId = user.AppUserId, DeliveryStatus = "pending"
                    }]
                };
                _dbContext.Notifications.Add(notice);
                applied = new(violation.ViolationRecordId, deduction, user.CredibilityScore, false,
                    SupportDeductedPoints: violation.AppliedSupportPointDeduction, SupportBalanceAfter: supportBalance,
                    SuspensionMinutes: penalty.SuspensionMinutes, PermanentSuspension: violation.AppliedPermanentSuspension,
                    SuspendedUntil: ends,
                    BanEmail: starts.HasValue ? new(user.Email, behavior.BehaviorName, reviewNote, reportId,
                        starts.Value, ends, violation.AppliedPermanentSuspension, Scheduled: true) : null,
                    Notice: notice, SuspendedFrom: starts, AppealDeadline: violation.AppealDeadline);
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
