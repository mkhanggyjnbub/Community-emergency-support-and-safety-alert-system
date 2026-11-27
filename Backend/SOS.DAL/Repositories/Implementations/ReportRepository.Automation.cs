using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Implementations;

public sealed partial class ReportRepository
{
    // Called inside the create transaction while the target advisory lock is held.
    private async Task AutoConcludeAsync(Report submitted, string targetType, Guid targetId,
        Guid behaviorId, DateTime now, CancellationToken cancellationToken)
    {
        // A manual Invalid decision can run without the target lock. Lock rows
        // before counting so it cannot be overwritten from a stale snapshot.
        var targetReportIds = await TargetReports(targetType, targetId).Select(r => r.ReportId).ToArrayAsync(cancellationToken);
        await _dbContext.Reports.FromSqlInterpolated(
            $"SELECT * FROM report WHERE report_id = ANY({targetReportIds}) ORDER BY report_id FOR UPDATE")
            .ToListAsync(cancellationToken);
        var behaviorJson = JsonSerializer.Serialize(new { behaviorId });
        var matchingIds = _dbContext.SystemActivityLogs.Where(l => l.EntityType == "report"
            && l.ActionCode == "REPORT_CREATED" && l.Result == "success"
            && EF.Functions.JsonContains(l.Metadata!, behaviorJson)).Select(l => l.EntityId);
        var group = await TargetReports(targetType, targetId)
            .Where(r => matchingIds.Contains(r.ReportId) && (r.Status == "pending" || r.Status == "reviewing" || r.Status == "valid"))
            .Select(r => new { r.ReportId, r.ReporterUserId, r.Status }).ToListAsync(cancellationToken);
        if (targetType != "sos" && group.Select(r => r.ReporterUserId).Distinct().Count() < 3) return;

        var penalties = await _dbContext.Penalties.AsNoTracking().Where(p => p.BehaviorId == behaviorId && p.IsActive)
            .Select(p => new { p.PenaltyId, p.CredibilityDeduction }).Take(2).ToListAsync(cancellationToken);
        if (penalties.Count != 1)
            throw new InvalidOperationException("This behavior must have exactly one active penalty before automatic review can complete. Please contact support.");
        var penalty = penalties[0];
        var note = targetType == "sos" ? "Automatically approved: reported by a participating Supporter."
            : "Automatically approved: three distinct users reported the same target and violation behavior.";
        var applied = await ApplyCredibilityAsync(submitted, null, note, now, behaviorId, penalty.PenaltyId,
            penalty.CredibilityDeduction, cancellationToken);
        var pendingIds = group.Where(r => r.Status != "valid").Select(r => r.ReportId).ToArray();
        var reports = await _dbContext.Reports.Where(r => pendingIds.Contains(r.ReportId)).OrderBy(r => r.ReportId).ToListAsync(cancellationToken);
        foreach (var report in reports)
        {
            var previousStatus = report.Status;
            report.Status = "valid"; report.ReviewedByStaffId = null; report.ReviewedAt = now; report.ReviewNote = note;
            var primary = report.ReportId == submitted.ReportId;
            _dbContext.SystemActivityLogs.Add(new SystemActivityLog {
                ActivityLogId = Guid.CreateVersion7(), ActionCode = "REPORT_STATUS_UPDATE", EntityType = "report",
                EntityId = report.ReportId, Result = "success", CreatedAt = now,
                Metadata = JsonSerializer.Serialize(new { previousStatus, status = "valid", reviewNote = note, automatic = true,
                    selectedBehaviorId = behaviorId, selectedPenaltyId = penalty.PenaltyId,
                    violationRecordId = applied.ViolationRecordId, deductedPoints = primary ? applied.DeductedPoints : 0,
                    balanceAfter = applied.BalanceAfter, alreadyApplied = !primary || applied.AlreadyApplied, skippedReason = applied.SkippedReason })
            });
        }
        await HideReportedContentAsync(targetType, targetId, now, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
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
}
