using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Comments;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Reports;

namespace SOS.BLL.Services.Implementations;

public sealed class ReportService : IReportService
{
    private readonly IReportRepository _reportRepository;
    private readonly ICommentRepository _commentRepository;
    private readonly TimeProvider _timeProvider;

    public ReportService(
        IReportRepository reportRepository,
        ICommentRepository commentRepository,
        TimeProvider timeProvider)
    {
        _reportRepository = reportRepository;
        _commentRepository = commentRepository;
        _timeProvider = timeProvider;
    }

    public async Task<CommentReportResponse> CreateCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        string reason,
        CancellationToken cancellationToken)
    {
        if (reporterUserId == Guid.Empty || commentId == Guid.Empty)
            throw new ArgumentException("Reporter and comment identifiers are required.");
        var normalizedReason = reason?.Trim() ?? string.Empty;
        if (normalizedReason.Length is < 1 or > 1000)
            throw new ArgumentException("Report reason must contain between 1 and 1000 characters.");
        var comment = await _commentRepository.FindPublishedAsync(commentId, cancellationToken)
            ?? throw new KeyNotFoundException("Comment not found.");
        if (comment.AuthorUserId == reporterUserId)
            throw new InvalidOperationException("You cannot report your own comment.");
        if (await _reportRepository.HasPendingCommentReportAsync(reporterUserId, commentId, cancellationToken))
            throw new InvalidOperationException("You already have a pending report for this comment.");
        var report = await _reportRepository.CreateCommentReportAsync(
            reporterUserId,
            commentId,
            normalizedReason,
            _timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
        return new CommentReportResponse(report.ReportId, commentId, report.Status, report.CreatedAt);
    }

    public async Task<CommentReportListResponse> GetCommentReportsAsync(
        CommentReportListRequest request,
        CancellationToken cancellationToken)
    {
        var status = NormalizeReportStatus(request.Status, allowPending: true);
        var page = request.Page is < 1 or > 1_000_000 ? 1 : request.Page;
        var pageSize = request.PageSize <= 0 ? 20 : Math.Min(request.PageSize, 100);
        var (items, totalCount) = await _reportRepository.GetCommentReportsAsync(
            request.CommentId,
            status,
            page,
            pageSize,
            cancellationToken);
        return new CommentReportListResponse(
            items.Select(item => new CommentReportListItemResponse(
                item.ReportId,
                item.CommentId,
                item.Reason,
                item.Status,
                item.ReporterUserId,
                item.ReporterName,
                item.CommentAuthorUserId,
                item.CommentAuthorName,
                item.CommentContent,
                item.CheckpointId != null ? "checkpoint" : item.RouteId != null ? "dangerous_route" : "danger_zone",
                item.CheckpointId ?? item.RouteId ?? item.ZoneId!.Value,
                item.CreatedAt,
                item.ReviewedByStaffId,
                item.ReviewNote,
                item.ReviewedAt)).ToArray(),
            totalCount,
            page,
            pageSize,
            totalCount == 0 ? 0 : (int)Math.Ceiling((double)totalCount / pageSize),
            status);
    }

    public async Task ReviewCommentReportAsync(
        Guid reportId,
        Guid reviewerStaffId,
        ReviewCommentReportRequest request,
        CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty || reviewerStaffId == Guid.Empty)
            throw new ArgumentException("Report and reviewer identifiers are required.");
        var status = NormalizeReportStatus(request.Status, allowPending: false);
        var note = request.ReviewNote?.Trim();
        if (note?.Length > 1000) throw new ArgumentException("Review note cannot exceed 1000 characters.");
        if (!await _reportRepository.ReviewCommentReportAsync(
                reportId,
                reviewerStaffId,
                status,
                string.IsNullOrEmpty(note) ? null : note,
                _timeProvider.GetUtcNow().UtcDateTime,
                cancellationToken))
            throw new KeyNotFoundException("Report not found.");
    }

    private static string NormalizeReportStatus(string? value, bool allowPending) => value?.Trim().ToLowerInvariant() switch
    {
        "pending" when allowPending => "pending",
        "reviewing" when allowPending => "reviewing",
        "valid" => "valid",
        "invalid" => "invalid",
        _ => throw new ArgumentException("Report status is invalid.")
    };
}
