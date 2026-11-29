namespace SOS.DAL.Repositories.Models;

public sealed record PendingCommentModeration(Guid AnalysisId, Guid CommentId, string Content,
    string TargetType, Guid TargetId);
