namespace SOS.BLL.DTOs.Reports;

public sealed record CommentReportListRequest(
    Guid? CommentId = null,
    string Status = "pending",
    int Page = 1,
    int PageSize = 20);

public sealed record CommentReportListItemResponse(
    Guid ReportId,
    Guid CommentId,
    string Reason,
    string Status,
    Guid ReporterUserId,
    string ReporterName,
    Guid CommentAuthorUserId,
    string CommentAuthorName,
    string CommentContent,
    string TargetType,
    Guid TargetId,
    DateTime CreatedAt,
    Guid? ReviewedByStaffId,
    string? ReviewNote,
    DateTime? ReviewedAt);

public sealed record CommentReportListResponse(
    IReadOnlyList<CommentReportListItemResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    string Status);

public sealed record ReviewCommentReportRequest(string Status, string? ReviewNote,
    string? ExpectedStatus = null, DateTime? ExpectedReviewedAt = null, Guid? BehaviorId = null, Guid? PenaltyId = null);
