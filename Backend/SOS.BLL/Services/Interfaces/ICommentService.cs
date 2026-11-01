using SOS.BLL.DTOs.Comments;

namespace SOS.BLL.Services.Interfaces;

public interface ICommentService
{
    Task<CommentListResponse> GetAsync(
        CommentListRequest request,
        Guid? actorId,
        string? actorRole,
        CancellationToken cancellationToken);

    Task<CommentResponse> CreateAsync(
        Guid authorUserId,
        CreateCommentRequest request,
        CancellationToken cancellationToken);

    Task<string> RequireRealtimeAccessAsync(
        string targetType,
        Guid targetId,
        string actorRole,
        CancellationToken cancellationToken);

    Task DeleteAsync(
        Guid commentId,
        Guid actorId,
        string actorRole,
        bool isStaff,
        string? reason,
        CancellationToken cancellationToken);
}
