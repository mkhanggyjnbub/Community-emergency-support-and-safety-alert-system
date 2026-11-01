using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class ReportRepository : GenericRepository<Report>, IReportRepository
{
    private readonly SosDbContext _dbContext;

    public ReportRepository(SosDbContext dbContext)
        : base(dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> HasPendingCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        CancellationToken cancellationToken) =>
        _dbContext.Reports.AsNoTracking().AnyAsync(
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
        var report = new Report
        {
            ReportId = Guid.CreateVersion7(),
            ReporterUserId = reporterUserId,
            CommentId = commentId,
            Reason = reason,
            Status = "pending",
            CreatedAt = createdAt
        };
        _dbContext.Reports.Add(report);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return report;
    }

    public async Task<(IReadOnlyList<CommentReportData> Items, int TotalCount)> GetCommentReportsAsync(
        Guid? commentId,
        string status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Reports.AsNoTracking()
            .Where(item => item.CommentId != null && item.Status == status);
        if (commentId.HasValue) query = query.Where(item => item.CommentId == commentId.Value);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(item => item.CreatedAt)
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

    public async Task<bool> ReviewCommentReportAsync(
        Guid reportId,
        Guid reviewerStaffId,
        string status,
        string? reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken)
    {
        var report = await _dbContext.Reports.SingleOrDefaultAsync(
            item => item.ReportId == reportId
                && item.CommentId != null
                && (item.Status == "pending" || item.Status == "reviewing"),
            cancellationToken);
        if (report is null) return false;
        report.Status = status;
        report.ReviewedByStaffId = reviewerStaffId;
        report.ReviewNote = reviewNote;
        report.ReviewedAt = reviewedAt;
        _dbContext.SystemActivityLogs.Add(new SystemActivityLog
        {
            ActivityLogId = Guid.CreateVersion7(),
            ActorStaffId = reviewerStaffId,
            ActionCode = "COMMENT_REPORT_REVIEW",
            EntityType = "report",
            EntityId = reportId,
            Result = "success",
            Metadata = JsonSerializer.Serialize(new { status, reviewNote, report.CommentId }),
            CreatedAt = reviewedAt
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
