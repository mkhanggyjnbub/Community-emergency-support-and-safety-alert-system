using SOS.BLL.DTOs.Comments;

namespace SOS.BLL.Services.Interfaces;

public interface ICommentRealtimePublisher
{
    Task PublishCreatedAsync(
        CommentCreatedRealtimeEvent change,
        CancellationToken cancellationToken = default);

    Task PublishDeletedAsync(
        CommentDeletedRealtimeEvent change,
        CancellationToken cancellationToken = default);
}
