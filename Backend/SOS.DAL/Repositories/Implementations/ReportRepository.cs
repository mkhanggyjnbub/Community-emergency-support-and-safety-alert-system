using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed partial class ReportRepository : GenericRepository<Report>, IReportRepository
{
    private readonly SosDbContext _dbContext;

    private readonly IReportAccessContext? _access;

    public ReportRepository(SosDbContext dbContext, IReportAccessContext? access = null)
        : base(dbContext)
    {
        _dbContext = dbContext; _access = access;
    }

    public Task<int> CountCreatedByReporterSinceAsync(Guid reporterUserId, DateTime since,
        CancellationToken cancellationToken) => _dbContext.Reports.AsNoTracking()
        .CountAsync(report => report.ReporterUserId == reporterUserId && report.CreatedAt >= since,
            cancellationToken);

    // Apply authorization before counting and paging, including subject aggregates.
    private IQueryable<Report> VisibleReports() => ForStaffRole(_dbContext.Reports, _access?.StaffRole);

    internal static IQueryable<Report> ForStaffRole(IQueryable<Report> reports, string? role) => role switch
    {
        "Administrator" => reports.Where(r => r.CommentId != null),
        "MapModerator" => reports.Where(r => r.CommentId == null && r.SosRequestId == null && (r.CheckpointId != null || r.RouteId != null || r.ZoneId != null)),
        "Dispatcher" => reports.Where(r => (r.SosRequestId != null || r.ReportedAppUserId != null) && r.CommentId == null),
        _ => reports
    };
    public async Task<Guid?> GetSupporterReportSosIdAsync(Report report, CancellationToken cancellationToken)
    {
        var metadata = await _dbContext.SystemActivityLogs.AsNoTracking()
            .Where(log => log.EntityType == "report" && log.ActionCode == "REPORT_CREATED" &&
                log.Result == "success" && log.EntityId == report.ReportId)
            .OrderByDescending(log => log.CreatedAt)
            .Select(log => log.Metadata)
            .FirstOrDefaultAsync(cancellationToken);
        if (metadata is null) return null;

        using var document = JsonDocument.Parse(metadata);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            ReadGuid(document.RootElement, "rescueRequestId") is not Guid rescueId)
            return null;

        return await _dbContext.RescueRequests.AsNoTracking()
            .Where(rescue => rescue.RescueRequestId == rescueId &&
                rescue.SupporterUserId == report.ReportedAppUserId &&
                rescue.SosRequest.RequesterUserId == report.ReporterUserId)
            .Select(rescue => (Guid?)rescue.SosRequestId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<Report?> GetDetailAsync(Guid reportId, CancellationToken cancellationToken) =>
        VisibleReports().AsNoTracking()
            .Include(r => r.ReporterUser).Include(r => r.ReviewedByStaff)
            .Include(r => r.Checkpoint).Include(r => r.Route).Include(r => r.Zone)
            .Include(r => r.Comment).ThenInclude(c => c!.AuthorUser)
            .Include(r => r.ReportedAppUser).Include(r => r.ReportedStaff).Include(r => r.SosRequest)
            .SingleOrDefaultAsync(r => r.ReportId == reportId, cancellationToken);

    public async Task<IReadOnlyList<SystemActivityLog>> GetStatusHistoryAsync(Guid reportId,
        CancellationToken cancellationToken) => await _dbContext.SystemActivityLogs.AsNoTracking()
        .Where(l => l.EntityType == "report" && l.EntityId == reportId && l.Result == "success"
            && (l.ActionCode == "REPORT_STATUS_UPDATE" || l.ActionCode == "COMMENT_REPORT_REVIEW"))
        .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.ActivityLogId)
        .Take(100).ToListAsync(cancellationToken);

    public async Task<ReportStatusWriteResult> UpdateStatusAsync(Guid reportId, Guid reviewerStaffId,
        string expectedStatus, DateTime? expectedReviewedAt, string status, string? reviewNote,
        DateTime reviewedAt, CancellationToken cancellationToken)
    {
        if (status == "valid") throw new ArgumentException("Valid reports must use the penalty conclusion workflow.");
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var reopening = expectedStatus == "invalid" && status == "pending";
        (string Type, Guid Id)? reopenTarget = null;
        if (reopening)
        {
            var snapshot = await VisibleReports().AsNoTracking().SingleOrDefaultAsync(item => item.ReportId == reportId, cancellationToken);
            if (snapshot is null) return new(ReportStatusWriteOutcome.NotFound);
            var target = ReportTarget(snapshot);
            if (target.Type == "report") return new(ReportStatusWriteOutcome.Conflict);
            await LockTargetReportsAsync(target.Type, target.Id, cancellationToken);
            reopenTarget = target;
        }

        var rows = await _dbContext.Reports.FromSqlInterpolated(
            $"SELECT * FROM report WHERE report_id = {reportId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var report = rows.SingleOrDefault();
        if (report is null) return new(ReportStatusWriteOutcome.NotFound);
        if (report.Status != expectedStatus || report.ReviewedAt != expectedReviewedAt)
            return new(ReportStatusWriteOutcome.Conflict);

        if (reopenTarget is { } reopened && (report.ReviewedByStaffId is not null
            || (await GetAiAnalysisAsync(reportId, cancellationToken))?.Recommendation != "reject"
            || await TargetReports(reopened.Type, reopened.Id).AnyAsync(item => item.ReportId != reportId
                && item.ReporterUserId == report.ReporterUserId
                && (item.Status == "pending" || item.Status == "reviewing"), cancellationToken)))
            return new(ReportStatusWriteOutcome.Conflict);

        var previousStatus = report.Status;
        // PostgreSQL timestamps have microsecond precision. Return exactly the
        // value persisted so the next optimistic check does not fail on rounding.
        reviewedAt = new DateTime(reviewedAt.Ticks - reviewedAt.Ticks % 10, DateTimeKind.Utc);
        if (report.ReviewedAt is DateTime previousTime && reviewedAt <= previousTime)
            reviewedAt = previousTime.AddTicks(10);
        report.Status = status;
        report.ReviewedByStaffId = reviewerStaffId;
        report.ReviewNote = reviewNote;
        report.ReviewedAt = reviewedAt;
        _dbContext.SystemActivityLogs.Add(new SystemActivityLog
        {
            ActivityLogId = Guid.CreateVersion7(), ActorStaffId = reviewerStaffId,
            ActionCode = "REPORT_STATUS_UPDATE", EntityType = "report", EntityId = reportId,
            Result = "success", CreatedAt = reviewedAt,
            Metadata = JsonSerializer.Serialize(new { previousStatus, status, reviewNote })
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ReportStatusWriteOutcome.Updated, report);
    }

    public async Task<Report?> CreateIfNoActiveReportAsync(
        Guid reporterUserId, string targetType, Guid targetId, string reason,
        DateTime createdAt, CancellationToken cancellationToken) =>
        await CreateWithImageIfNoActiveReportAsync(reporterUserId, targetType, targetId, reason, createdAt, null, cancellationToken);

    public Task<Report?> CreateWithImageIfNoActiveReportAsync(
        Guid reporterUserId, string targetType, Guid targetId, string reason,
        DateTime createdAt, string? imageUrl, CancellationToken cancellationToken) =>
        CreateCoreAsync(reporterUserId, targetType, targetId, reason, createdAt, imageUrl, null, cancellationToken);

    public Task<Report?> CreateWithBehaviorAsync(Guid reporterUserId, string targetType, Guid targetId, string reason,
        DateTime createdAt, Guid behaviorId, string? imageUrl, CancellationToken cancellationToken) =>
        CreateCoreAsync(reporterUserId, targetType, targetId, reason, createdAt, imageUrl, behaviorId, cancellationToken);

    public async Task<Guid> ResolveSupporterReportTargetAsync(Guid reporterUserId, Guid rescueRequestId,
        DateTime now, CancellationToken cancellationToken)
    {
        var rescue = await _dbContext.RescueRequests.AsNoTracking()
            .Where(r => r.RescueRequestId == rescueRequestId && r.SosRequest.RequesterUserId == reporterUserId
                && r.SosRequest.RequesterUser.UserType == "Customer" && r.SosRequest.RequesterUser.Status == "active"
                && r.SupporterUserId != reporterUserId && r.SupporterUser.UserType == "Supporter")
            .Select(r => new { r.SupporterUserId, r.Status, r.RespondedAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (rescue is null) throw new KeyNotFoundException("The rescue is unavailable.");
        if (rescue.Status is not ("accepted" or "en_route" or "arrived" or "reserved" or "pending_review" or "completed" or "cancelled")
            || rescue.RespondedAt is not DateTime acceptedAt)
            throw new InvalidOperationException("The Supporter has not accepted this rescue.");
        if (acceptedAt > now.AddMinutes(-3))
            throw new InvalidOperationException("You can report the Supporter three minutes after they accept the rescue.");
        return rescue.SupporterUserId;
    }

    private async Task<Report?> CreateCoreAsync(Guid reporterUserId, string targetType, Guid targetId, string reason,
        DateTime createdAt, string? imageUrl, Guid? behaviorId, CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        Guid? rescueRequestId = targetType == "supporter" ? targetId : null;
        if (rescueRequestId is Guid rescueId)
        {
            if (!behaviorId.HasValue) throw new ArgumentException("Select a violation behavior before reporting a Supporter.");
            targetId = await ResolveSupporterReportTargetAsync(reporterUserId, rescueId, createdAt, cancellationToken);
            targetType = "app_user";
        }
        await LockTargetReportsAsync(targetType, targetId, cancellationToken);
        // All create entry points share this transaction lock, including the legacy
        // comment endpoint. It prevents concurrent active duplicates without a schema change.
        var key = $"report:create:{reporterUserId:N}:{targetType}:{targetId:N}";
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        if (await TargetReports(targetType, targetId).AnyAsync(r => r.ReporterUserId == reporterUserId
                && (r.Status == "pending" || r.Status == "reviewing"), cancellationToken))
            return null;

        if (targetType == "sos")
        {
            var eligible = await _dbContext.AppUsers.AnyAsync(u => u.AppUserId == reporterUserId && u.Status == "active" && u.UserType == "Supporter", cancellationToken)
                && await _dbContext.RescueRequests.AnyAsync(r => r.SosRequestId == targetId && r.SupporterUserId == reporterUserId
                    && (r.Status == "accepted" || r.Status == "en_route" || r.Status == "arrived" || r.Status == "completed"), cancellationToken);
            if (!eligible) throw new UnauthorizedAccessException("Only a Supporter who participated in this rescue can report this SOS.");
            if (!behaviorId.HasValue) throw new ArgumentException("Select a violation behavior before reporting an SOS.");
        }
        // Lock the target while inserting so deletion/unpublishing cannot race validation.
        var mapType = targetType;
        var mapId = targetId;
        if (targetType == "comment")
        {
            var comment = await _dbContext.Comments.AsNoTracking().SingleOrDefaultAsync(
                c => c.CommentId == targetId && c.Status == "published", cancellationToken)
                ?? throw new KeyNotFoundException("The report target is unavailable.");
            mapType = comment.CheckpointId.HasValue ? "checkpoint" : comment.RouteId.HasValue ? "dangerous_route" : "danger_zone";
            mapId = comment.CheckpointId ?? comment.RouteId ?? comment.ZoneId
                ?? throw new KeyNotFoundException("The report target is unavailable.");
        }
        var visible = mapType switch
        {
            "checkpoint" => (await _dbContext.Checkpoints.FromSqlInterpolated(
                $"SELECT * FROM checkpoint WHERE checkpoint_id = {mapId} AND status = 'approved' FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken)).Count != 0,
            "dangerous_route" => (await _dbContext.DangerousRoutes.FromSqlInterpolated(
                $"SELECT * FROM dangerous_route WHERE route_id = {mapId} AND status = 'approved' FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken)).Count != 0,
            "danger_zone" => (await _dbContext.DangerZones.FromSqlInterpolated(
                $"SELECT * FROM danger_zone WHERE zone_id = {mapId} AND status = 'approved' FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken)).Count != 0,
            "sos" => (await _dbContext.SosRequests.FromSqlInterpolated(
                $"SELECT * FROM sos_request WHERE sos_request_id = {mapId} AND (status = 'resolved' OR triggered_at <= {createdAt.AddMinutes(-15)}) FOR SHARE")
                .AsNoTracking().ToListAsync(cancellationToken)).Count != 0,
            "app_user" => rescueRequestId.HasValue,
            _ => false
        };
        if (!visible) throw new KeyNotFoundException("The report target is unavailable.");
        if (targetType == "comment")
        {
            // Parent before child follows the map deletion lock order.
            var comments = await _dbContext.Comments.FromSqlInterpolated(
                $"SELECT * FROM comment WHERE comment_id = {targetId} AND status = 'published' FOR UPDATE")
                .AsNoTracking().ToListAsync(cancellationToken);
            var comment = comments.SingleOrDefault();
            if (comment is null || (comment.CheckpointId ?? comment.RouteId ?? comment.ZoneId) != mapId)
                throw new KeyNotFoundException("The report target is unavailable.");
        }
        var report = new Report
        {
            ReportId = Guid.CreateVersion7(), ReporterUserId = reporterUserId,
            CheckpointId = targetType == "checkpoint" ? targetId : null,
            RouteId = targetType == "dangerous_route" ? targetId : null,
            ZoneId = targetType == "danger_zone" ? targetId : null,
            CommentId = targetType == "comment" ? targetId : null,
            ReportedAppUserId = targetType == "app_user" ? targetId : null,
            SosRequestId = targetType == "sos" ? targetId : null, ImageUrl = imageUrl,
            Reason = reason, Status = "pending", CreatedAt = createdAt
        };
        _dbContext.Reports.Add(report);
        if (behaviorId.HasValue)
            _dbContext.SystemActivityLogs.Add(new SystemActivityLog {
                ActivityLogId = Guid.CreateVersion7(), ActorAppUserId = reporterUserId, ActionCode = "REPORT_CREATED",
                EntityType = "report", EntityId = report.ReportId, Result = "success", CreatedAt = createdAt,
                Metadata = JsonSerializer.Serialize(new { behaviorId, rescueRequestId })
            });
        await _dbContext.SaveChangesAsync(cancellationToken);
        // All submissions require manual review until automated moderation is integrated.
        await transaction.CommitAsync(cancellationToken);
        return report;
    }

    public async Task<(IReadOnlyList<ReportListData> Items, int TotalCount)> GetReportsAsync(
        string? targetType, Guid? targetId, string? status, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var query = targetType is null ? VisibleReports().AsNoTracking() : TargetReports(targetType, targetId);
        if (status is not null) query = query.Where(r => r.Status == status);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.ReportId)
            .Skip(checked((page - 1) * pageSize)).Take(pageSize)
            .Select(r => new ReportListData(r.ReportId, r.CheckpointId, r.RouteId, r.ZoneId, r.CommentId,
                r.ReportedAppUserId, r.ReportedStaffId, r.Reason, r.Status, r.ReporterUserId,
                r.ReporterUser.FullName, r.CreatedAt, r.ReviewedByStaffId, r.ReviewNote, r.ReviewedAt, r.SosRequestId))
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    private IQueryable<Report> TargetReports(string type, Guid? id) => type switch
    {
        "sos" => VisibleReports().AsNoTracking().Where(r => r.SosRequestId != null && (!id.HasValue || r.SosRequestId == id)),
        "checkpoint" => VisibleReports().AsNoTracking().Where(r => r.CheckpointId != null && (!id.HasValue || r.CheckpointId == id)),
        "dangerous_route" => VisibleReports().AsNoTracking().Where(r => r.RouteId != null && (!id.HasValue || r.RouteId == id)),
        "danger_zone" => VisibleReports().AsNoTracking().Where(r => r.ZoneId != null && (!id.HasValue || r.ZoneId == id)),
        "comment" => VisibleReports().AsNoTracking().Where(r => r.CommentId != null && (!id.HasValue || r.CommentId == id)),
        "app_user" => VisibleReports().AsNoTracking().Where(r => r.ReportedAppUserId != null && (!id.HasValue || r.ReportedAppUserId == id)),
        "staff" => VisibleReports().AsNoTracking().Where(r => r.ReportedStaffId != null && (!id.HasValue || r.ReportedStaffId == id)),
        _ => throw new ArgumentException("Report target type is invalid.")
    };

    public Task<bool> HasPendingCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        CancellationToken cancellationToken) =>
        VisibleReports().AsNoTracking().AnyAsync(
            item => item.ReporterUserId == reporterUserId
                && item.CommentId == commentId
                && (item.Status == "pending" || item.Status == "reviewing"),
            cancellationToken);

    public async Task<Report> CreateCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        string reason,
        DateTime createdAt,
        CancellationToken cancellationToken)
    {
        return await CreateIfNoActiveReportAsync(reporterUserId, "comment", commentId, reason,
            createdAt, cancellationToken)
            ?? throw new InvalidOperationException("You already have an active report for this item.");
    }

    public async Task<(IReadOnlyList<CommentReportData> Items, int TotalCount)> GetCommentReportsAsync(
        Guid? commentId,
        string status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = VisibleReports().AsNoTracking()
            .Where(item => item.CommentId != null && item.Status == status);
        if (commentId.HasValue) query = query.Where(item => item.CommentId == commentId.Value);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.ReportId)
            .Skip(checked((page - 1) * pageSize))
            .Take(pageSize)
            .Select(item => new CommentReportData(
                item.ReportId,
                item.CommentId!.Value,
                item.Reason,
                item.Status,
                item.ReporterUserId,
                item.ReporterUser.FullName,
                item.Comment!.AuthorUserId,
                item.Comment.AuthorUser.FullName,
                item.Comment.Content,
                item.Comment.CheckpointId,
                item.Comment.RouteId,
                item.Comment.ZoneId,
                item.CreatedAt,
                item.ReviewedByStaffId,
                item.ReviewNote,
                item.ReviewedAt))
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

}
