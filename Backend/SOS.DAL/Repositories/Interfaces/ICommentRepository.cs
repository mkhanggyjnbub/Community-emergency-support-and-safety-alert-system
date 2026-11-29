using SOS.DAL.Repositories.Models;
using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface ICommentRepository
{
    Task<CommentTargetData?> FindTargetAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<CommentData> Items, int TotalCount)> GetPublishedAsync(
        string targetType,
        Guid targetId,
        int page,
        int pageSize,
        bool oldestFirst,
        CancellationToken cancellationToken);

    Task<CommentData?> FindPublishedAsync(Guid commentId, CancellationToken cancellationToken);

    Task<bool> ParentBelongsToTargetAsync(
        Guid parentCommentId,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetRecentContentsAsync(
        Guid authorUserId,
        string targetType,
        Guid targetId,
        DateTime since,
        CancellationToken cancellationToken);

    Task<CommentData> CreateAsync(
        Guid authorUserId,
        string targetType,
        Guid targetId,
        Guid? parentCommentId,
        string content,
        DateTime createdAt,
        CommentModerationAnalysis? moderation,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PendingCommentModeration>> GetPendingModerationAsync(int count, CancellationToken cancellationToken);

    Task<bool> CompletePendingModerationAsync(Guid analysisId, CommentModerationAnalysis moderation,
        CancellationToken cancellationToken);

    Task<CommentDeleteData?> GetDeleteDataAsync(Guid commentId, CancellationToken cancellationToken);

    Task<bool> SoftDeleteAsync(
        Guid commentId,
        Guid? actorUserId,
        Guid? actorStaffId,
        string? reason,
        DateTime deletedAt,
        CancellationToken cancellationToken);
}
