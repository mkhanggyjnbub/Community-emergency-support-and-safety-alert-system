using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class CommentRepository : ICommentRepository
{
    private readonly SosDbContext _dbContext;

    public CommentRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<CommentTargetData?> FindTargetAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        if (targetType == "checkpoint")
        {
            return await _dbContext.Checkpoints.AsNoTracking()
                .Where(item => item.CheckpointId == targetId)
                .Select(item => new CommentTargetData(targetType, targetId, item.Status, item.CheckpointName, item.Description, item.CreatedByAppUserId))
                .SingleOrDefaultAsync(cancellationToken);
        }
        if (targetType == "dangerous_route")
        {
            return await _dbContext.DangerousRoutes.AsNoTracking()
                .Where(item => item.RouteId == targetId)
                .Select(item => new CommentTargetData(targetType, targetId, item.Status, item.RouteName, item.Description, item.CreatedByAppUserId))
                .SingleOrDefaultAsync(cancellationToken);
        }
        return await _dbContext.DangerZones.AsNoTracking()
            .Where(item => item.ZoneId == targetId)
            .Select(item => new CommentTargetData(targetType, targetId, item.Status, item.ZoneName, item.Description))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<CommentData> Items, int TotalCount)> GetPublishedAsync(
        string targetType,
        Guid targetId,
        int page,
        int pageSize,
        bool oldestFirst,
        CancellationToken cancellationToken)
    {
        var query = TargetQuery(targetType, targetId)
            .Where(item => item.Status == "published");
        var totalCount = await query.CountAsync(cancellationToken);
        query = oldestFirst
            ? query.OrderBy(item => item.CreatedAt).ThenBy(item => item.CommentId)
            : query.OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.CommentId);
        var items = await Project(query)
            .Skip(checked((page - 1) * pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public Task<CommentData?> FindPublishedAsync(Guid commentId, CancellationToken cancellationToken) =>
        Project(_dbContext.Comments.AsNoTracking()
                .Where(item => item.CommentId == commentId && item.Status == "published"))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ParentBelongsToTargetAsync(
        Guid parentCommentId,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken) =>
        TargetQuery(targetType, targetId).AnyAsync(
            item => item.CommentId == parentCommentId && item.Status == "published",
            cancellationToken);

    public async Task<IReadOnlyList<string>> GetRecentContentsAsync(
        Guid authorUserId,
        string targetType,
        Guid targetId,
        DateTime since,
        CancellationToken cancellationToken) =>
        await TargetQuery(targetType, targetId)
            .Where(item => item.AuthorUserId == authorUserId
                && item.Status != "deleted"
                && item.CreatedAt >= since)
            .Select(item => item.Content)
            .ToListAsync(cancellationToken);

    public async Task<CommentData> CreateAsync(
        Guid authorUserId,
        string targetType,
        Guid targetId,
        Guid? parentCommentId,
        string content,
        DateTime createdAt,
        CommentModerationAnalysis? moderation,
        CancellationToken cancellationToken)
    {
        var comment = new Comment
        {
            CommentId = Guid.CreateVersion7(),
            AuthorUserId = authorUserId,
            CheckpointId = targetType == "checkpoint" ? targetId : null,
            RouteId = targetType == "dangerous_route" ? targetId : null,
            ZoneId = targetType == "danger_zone" ? targetId : null,
            ParentCommentId = parentCommentId,
            Content = content,
            Status = moderation?.Decision.Action == "HIDE" ? "hidden" : "published",
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };
        _dbContext.Comments.Add(comment);
        _dbContext.AiAnalysisResults.Add(new AiAnalysisResult
        {
            AnalysisId = Guid.CreateVersion7(),
            Comment = comment,
            AnalysisType = "content_moderation",
            ResultPayload = moderation is null ? "{\"status\":\"pending\"}" : JsonSerializer.Serialize(moderation.Decision),
            ConfidenceScore = moderation?.Decision.Confidence,
            ModelVersion = moderation?.ModelVersion ?? "pending",
            ReviewStatus = "unreviewed",
            CreatedAt = moderation?.ModeratedAt ?? createdAt
        });
        // EF commits both rows in the same SaveChanges transaction.
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await Project(_dbContext.Comments.AsNoTracking()
                .Where(item => item.CommentId == comment.CommentId))
            .SingleAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PendingCommentModeration>> GetPendingModerationAsync(
        int count, CancellationToken cancellationToken) =>
        await _dbContext.AiAnalysisResults.AsNoTracking()
            .Where(item => item.AnalysisType == "content_moderation" && item.ModelVersion == "pending"
                && item.Comment != null && item.Comment.Status == "published")
            .OrderBy(item => item.CreatedAt)
            .Select(item => new PendingCommentModeration(item.AnalysisId, item.CommentId!.Value, item.Comment!.Content,
                item.Comment.CheckpointId != null ? "checkpoint" :
                    item.Comment.RouteId != null ? "dangerous_route" : "danger_zone",
                item.Comment.CheckpointId ?? item.Comment.RouteId ?? item.Comment.ZoneId!.Value))
            .Take(count)
            .ToListAsync(cancellationToken);

    public async Task<bool> CompletePendingModerationAsync(Guid analysisId,
        CommentModerationAnalysis moderation, CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var analysis = await _dbContext.AiAnalysisResults.AsNoTracking()
            .Where(item => item.AnalysisId == analysisId && item.ModelVersion == "pending")
            .Select(item => new { item.CommentId })
            .SingleOrDefaultAsync(cancellationToken);
        if (analysis?.CommentId is not Guid commentId) return false;
        var updated = await _dbContext.AiAnalysisResults
            .Where(item => item.AnalysisId == analysisId && item.ModelVersion == "pending")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ResultPayload, JsonSerializer.Serialize(moderation.Decision))
                .SetProperty(item => item.ConfidenceScore, moderation.Decision.Confidence)
                .SetProperty(item => item.ModelVersion, moderation.ModelVersion)
                .SetProperty(item => item.CreatedAt, moderation.ModeratedAt), cancellationToken);
        if (updated == 0) return false;
        if (moderation.Decision.Action == "HIDE")
            await _dbContext.Comments.Where(item => item.CommentId == commentId && item.Status == "published")
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, "hidden")
                    .SetProperty(item => item.UpdatedAt, moderation.ModeratedAt), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task<CommentDeleteData?> GetDeleteDataAsync(Guid commentId, CancellationToken cancellationToken) =>
        _dbContext.Comments.AsNoTracking()
            .Where(item => item.CommentId == commentId)
            .Select(item => new CommentDeleteData(
                item.CommentId,
                item.AuthorUserId,
                item.Status,
                item.CheckpointId != null ? "checkpoint" : item.RouteId != null ? "dangerous_route" : "danger_zone",
                item.CheckpointId ?? item.RouteId ?? item.ZoneId!.Value,
                item.Content))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> SoftDeleteAsync(
        Guid commentId,
        Guid? actorUserId,
        Guid? actorStaffId,
        string? reason,
        DateTime deletedAt,
        CancellationToken cancellationToken)
    {
        var comment = await _dbContext.Comments.SingleOrDefaultAsync(
            item => item.CommentId == commentId && item.Status == "published",
            cancellationToken);
        if (comment is null) return false;
        comment.Status = "deleted";
        comment.UpdatedAt = deletedAt;
        _dbContext.SystemActivityLogs.Add(new SystemActivityLog
        {
            ActivityLogId = Guid.CreateVersion7(),
            ActorAppUserId = actorUserId,
            ActorStaffId = actorStaffId,
            ActionCode = actorStaffId is null ? "COMMENT_DELETE_OWN" : "COMMENT_MODERATION_DELETE",
            EntityType = "comment",
            EntityId = commentId,
            Result = "success",
            Metadata = JsonSerializer.Serialize(new { reason }),
            CreatedAt = deletedAt
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private IQueryable<Comment> TargetQuery(string targetType, Guid targetId) => targetType switch
    {
        "checkpoint" => _dbContext.Comments.AsNoTracking().Where(item => item.CheckpointId == targetId),
        "dangerous_route" => _dbContext.Comments.AsNoTracking().Where(item => item.RouteId == targetId),
        _ => _dbContext.Comments.AsNoTracking().Where(item => item.ZoneId == targetId)
    };

    private static IQueryable<CommentData> Project(IQueryable<Comment> query) => query.Select(item => new CommentData(
        item.CommentId,
        item.AuthorUserId,
        item.AuthorUser.FullName,
        item.AuthorUser.AvatarUrl,
        item.AuthorUser.UserType,
        item.CheckpointId,
        item.RouteId,
        item.ZoneId,
        item.ParentCommentId,
        item.Content,
        item.Status,
        item.CreatedAt,
        item.UpdatedAt,
        item.Reports.Count(report => report.Status == "pending" || report.Status == "reviewing")));
}
