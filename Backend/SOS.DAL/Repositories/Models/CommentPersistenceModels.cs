namespace SOS.DAL.Repositories.Models;

public sealed record CommentTargetData(
    string TargetType,
    Guid TargetId,
    string Status,
    string? Name = null,
    string? Description = null,
    Guid? OwnerUserId = null);

public sealed record CommentData(
    Guid CommentId,
    Guid AuthorUserId,
    string AuthorName,
    string? AuthorAvatarUrl,
    string AuthorUserType,
    Guid? CheckpointId,
    Guid? RouteId,
    Guid? ZoneId,
    Guid? ParentCommentId,
    string Content,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int PendingReportCount);

public sealed record CommentDeleteData(
    Guid CommentId,
    Guid AuthorUserId,
    string Status,
    string TargetType,
    Guid TargetId,
    string Content);
