using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Comments;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Exceptions;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
using System.Text.Json;

namespace SOS.BLL.Services.Implementations;

public sealed class ReportService : IReportService
{
    private readonly IReportRepository _reportRepository;
    private readonly ICommentRepository _commentRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IUserRepository _users;

    public ReportService(
        IReportRepository reportRepository,
        ICommentRepository commentRepository,
        TimeProvider timeProvider,
        IUserRepository users)
    {
        _reportRepository = reportRepository;
        _commentRepository = commentRepository;
        _timeProvider = timeProvider;
        _users = users;
    }

    public async Task<ReportDetailResponse> GetByIdAsync(Guid reportId, CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty) throw new ArgumentException("A report identifier is required.");
        var report = await _reportRepository.GetDetailAsync(reportId, cancellationToken)
            ?? throw new KeyNotFoundException("Report not found.");
        var target = ToTarget(report);
        var history = await _reportRepository.GetStatusHistoryAsync(reportId, cancellationToken);
        return new(new(report.ReportId, target.Type, target.Id, report.Reason, report.Status,
            report.ReporterUserId, report.ReporterUser.FullName, report.CreatedAt,
            report.ReviewedByStaffId, report.ReviewNote, report.ReviewedAt), target,
            report.ReviewedByStaff?.FullName, NextStatuses(report.Status),
            history.Select(ToHistory).ToArray());
    }

    public async Task<UpdatedReportStatusResponse> UpdateStatusAsync(Guid reportId, Guid reviewerStaffId,
        UpdateReportStatusRequest request, CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty || reviewerStaffId == Guid.Empty)
            throw new ArgumentException("Report and reviewer identifiers are required.");
        ArgumentNullException.ThrowIfNull(request);
        var status = NormalizeReportStatus(request.Status, allowPending: true);
        var expected = NormalizeReportStatus(request.ExpectedStatus, allowPending: true);
        if (request.ExpectedReviewedAt is DateTime timestamp && timestamp.Kind != DateTimeKind.Utc)
            throw new ArgumentException("ExpectedReviewedAt must be a UTC timestamp ending in Z.");
        var note = request.ReviewNote?.Trim();
        if (note?.Length > 1000) throw new ArgumentException("Review note cannot exceed 1000 characters.");
        if (status is "valid" or "invalid" && string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("A review note is required when concluding a report.");
        if (!NextStatuses(expected).Contains(status))
            throw new ConflictException("This report status transition is not allowed. Refresh the report before continuing.");
        var result = await _reportRepository.UpdateStatusAsync(reportId, reviewerStaffId,
            expected, request.ExpectedReviewedAt, status, string.IsNullOrEmpty(note) ? null : note,
            _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        if (result.Outcome == ReportStatusWriteOutcome.NotFound) throw new KeyNotFoundException("Report not found.");
        if (result.Outcome == ReportStatusWriteOutcome.Conflict)
            throw new ConflictException("This report has already been updated by another reviewer. Refresh before continuing.");
        var report = result.Report ?? throw new InvalidOperationException("Report update did not return a result.");
        return new(report.ReportId, report.Status, report.ReviewedByStaffId!.Value,
            report.ReviewNote, report.ReviewedAt!.Value);
    }

    private static IReadOnlyList<string> NextStatuses(string status) => status switch
    {
        "pending" => ["reviewing"],
        "reviewing" => ["valid", "invalid"],
        _ => []
    };

    private static ReportTargetResponse ToTarget(Report report)
    {
        if (report.CheckpointId is Guid checkpointId)
            return new("checkpoint", checkpointId, report.Checkpoint is not null,
                report.Checkpoint?.CheckpointName, report.Checkpoint?.Description, report.Checkpoint?.Status);
        if (report.RouteId is Guid routeId)
            return new("dangerous_route", routeId, report.Route is not null,
                report.Route?.RouteName, report.Route?.Description, report.Route?.Status);
        if (report.ZoneId is Guid zoneId)
            return new("danger_zone", zoneId, report.Zone is not null,
                report.Zone?.ZoneName, report.Zone?.Description, report.Zone?.Status);
        if (report.CommentId is Guid commentId)
        {
            var comment = report.Comment;
            return new("comment", commentId, comment is not null, null, comment?.Content, comment?.Status,
                comment?.AuthorUserId, comment?.AuthorUser?.FullName,
                comment is null ? null : comment.CheckpointId.HasValue ? "checkpoint"
                    : comment.RouteId.HasValue ? "dangerous_route" : "danger_zone",
                comment?.CheckpointId ?? comment?.RouteId ?? comment?.ZoneId);
        }
        if (report.ReportedAppUserId is Guid userId)
            return new("app_user", userId, report.ReportedAppUser is not null,
                report.ReportedAppUser?.FullName, null, report.ReportedAppUser?.Status);
        if (report.ReportedStaffId is Guid staffId)
            return new("staff", staffId, report.ReportedStaff is not null,
                report.ReportedStaff?.FullName, null, report.ReportedStaff?.Status);
        throw new InvalidOperationException("Report target data is invalid.");
    }

    private static ReportStatusHistoryResponse ToHistory(SystemActivityLog log)
    {
        string? previous = null, status = null, note = null;
        // Historical comment-review records did not store previousStatus. Do not
        // invent it or expose raw audit metadata to the client.
        if (log.Metadata is not null)
        {
            using var data = JsonDocument.Parse(log.Metadata);
            var root = data.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("previousStatus", out var old) && old.ValueKind == JsonValueKind.String) previous = old.GetString();
                if (root.TryGetProperty("status", out var current) && current.ValueKind == JsonValueKind.String) status = current.GetString();
                if (root.TryGetProperty("reviewNote", out var text) && text.ValueKind == JsonValueKind.String) note = text.GetString();
            }
        }
        return new(log.ActivityLogId, previous, status ?? "unknown", log.ActorStaffId, note, log.CreatedAt);
    }

    public async Task<CreatedReportResponse> CreateAsync(Guid reporterUserId, CreateReportRequest request,
        CancellationToken cancellationToken)
    {
        if (reporterUserId == Guid.Empty) throw new UnauthorizedAccessException("A user account is required.");
        ArgumentNullException.ThrowIfNull(request);
        var targetType = NormalizeTargetType(request.TargetType, creating: true)!;
        if (request.TargetId == Guid.Empty) throw new ArgumentException("A report target identifier is required.");
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 1 or > 1000)
            throw new ArgumentException("Report reason must contain between 1 and 1000 characters.");
        var user = await _users.FirstOrDefaultAsync(u => u.AppUserId == reporterUserId, cancellationToken);
        if (user is null || user.Status != "active" || user.UserType is not ("Customer" or "Supporter"))
            throw new UnauthorizedAccessException("An active Customer or Supporter account is required.");

        var parentType = targetType;
        var parentId = request.TargetId;
        if (targetType == "comment")
        {
            var comment = await _commentRepository.FindPublishedAsync(request.TargetId, cancellationToken)
                ?? throw new KeyNotFoundException("The report target is unavailable.");
            if (comment.AuthorUserId == reporterUserId)
                throw new InvalidOperationException("You cannot report your own comment.");
            parentType = comment.CheckpointId.HasValue ? "checkpoint"
                : comment.RouteId.HasValue ? "dangerous_route" : "danger_zone";
            parentId = comment.CheckpointId ?? comment.RouteId ?? comment.ZoneId
                ?? throw new KeyNotFoundException("The report target is unavailable.");
        }
        var target = await _commentRepository.FindTargetAsync(parentType, parentId, cancellationToken);
        if (target is null || target.Status != "approved")
            throw new KeyNotFoundException("The report target is unavailable.");

        var report = await _reportRepository.CreateIfNoActiveReportAsync(reporterUserId, targetType,
            request.TargetId, reason, _timeProvider.GetUtcNow().UtcDateTime, cancellationToken)
            ?? throw new InvalidOperationException("You already have an active report for this item.");
        return new(report.ReportId, targetType!, request.TargetId, report.Status, report.CreatedAt);
    }

    public async Task<ReportListResponse> GetAsync(ReportListRequest request, CancellationToken cancellationToken)
    {
        var type = NormalizeTargetType(request.TargetType, creating: false);
        var status = string.IsNullOrWhiteSpace(request.Status) ? null
            : NormalizeReportStatus(request.Status, allowPending: true);
        if (request.TargetId == Guid.Empty || (request.TargetId.HasValue && type is null))
            throw new ArgumentException("A non-empty targetId requires targetType.");
        if (request.Page is < 1 or > 1_000_000 || request.PageSize is < 1 or > 100)
            throw new ArgumentException("Page must be between 1 and 1000000; pageSize must be between 1 and 100.");
        var (items, count) = await _reportRepository.GetReportsAsync(type, request.TargetId, status,
            request.Page, request.PageSize, cancellationToken);
        return new(items.Select(item =>
        {
            var targetType = item.CheckpointId.HasValue ? "checkpoint" : item.RouteId.HasValue ? "dangerous_route"
                : item.ZoneId.HasValue ? "danger_zone" : item.CommentId.HasValue ? "comment"
                : item.ReportedAppUserId.HasValue ? "app_user" : "staff";
            var id = item.CheckpointId ?? item.RouteId ?? item.ZoneId ?? item.CommentId
                ?? item.ReportedAppUserId ?? item.ReportedStaffId
                ?? throw new InvalidOperationException("Report target data is invalid.");
            return new ReportListItemResponse(item.ReportId, targetType, id, item.Reason, item.Status,
                item.ReporterUserId, item.ReporterName, item.CreatedAt, item.ReviewedByStaffId,
                item.ReviewNote, item.ReviewedAt);
        }).ToArray(), count, request.Page, request.PageSize,
            (int)Math.Ceiling((double)count / request.PageSize));
    }

    private static string? NormalizeTargetType(string? value, bool creating) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" when !creating => null,
        "checkpoint" => "checkpoint",
        "dangerous_route" => "dangerous_route",
        "danger_zone" => "danger_zone",
        "comment" => "comment",
        "app_user" when !creating => "app_user",
        "staff" when !creating => "staff",
        _ => throw new ArgumentException(creating
            ? "Supported report targets are checkpoint, dangerous_route, danger_zone and comment. SOS reporting is not available yet."
            : "Report target type is invalid.")
    };

    public async Task<CommentReportResponse> CreateCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        string reason,
        CancellationToken cancellationToken)
    {
        var report = await CreateAsync(reporterUserId, new("comment", commentId, reason), cancellationToken);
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
        ArgumentNullException.ThrowIfNull(request);
        var report = await _reportRepository.GetDetailAsync(reportId, cancellationToken);
        if (report?.CommentId is null)
            throw new KeyNotFoundException("Report not found.");
        await UpdateStatusAsync(reportId, reviewerStaffId,
            new(request.Status, request.ExpectedStatus ?? "", request.ExpectedReviewedAt, request.ReviewNote), cancellationToken);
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
