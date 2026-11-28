using System.Text.Json.Serialization;

namespace SOS.BLL.DTOs.Comments;

public sealed record CommentListRequest(
    string TargetType,
    Guid TargetId,
    int Page = 1,
    int PageSize = 10,
    string Sort = "newest");

public sealed record CreateCommentRequest(
    string TargetType,
    Guid TargetId,
    string Content,
    Guid? ParentCommentId = null,
    Guid? ClientRequestId = null);

public sealed record CommentCreateErrorResponse(
    string Code,
    string Message,
    int? RetryAfterSeconds = null);

public sealed record DeleteCommentRequest(string? Reason = null);

public sealed record ReportCommentRequest(string Reason);

public sealed record CommentAuthorResponse(
    Guid UserId,
    string FullName,
    string? AvatarUrl,
    string UserType);

public sealed record CommentResponse(
    Guid CommentId,
    string TargetType,
    Guid TargetId,
    Guid? ParentCommentId,
    string Content,
    CommentAuthorResponse Author,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool CanDelete,
    bool CanReport,
    int PendingReportCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CooldownSeconds = null,
    string Status = "published");

public sealed record CommentListResponse(
    IReadOnlyList<CommentResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    string Sort);

public sealed record CommentReportResponse(
    Guid ReportId,
    Guid CommentId,
    string Status,
    DateTime CreatedAt);

public sealed record CommentCreatedRealtimeEvent(
    Guid EventId,
    string TargetType,
    Guid TargetId,
    Guid CommentId,
    DateTime OccurredAt);

public sealed record CommentDeletedRealtimeEvent(
    Guid EventId,
    string TargetType,
    Guid TargetId,
    Guid CommentId,
    DateTime OccurredAt);
