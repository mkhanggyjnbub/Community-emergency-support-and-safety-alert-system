using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface ICommentModerationClient
{
    Task<CommentModerationAnalysis> AnalyzeAsync(CommentModerationRequest request, CancellationToken cancellationToken);
}
