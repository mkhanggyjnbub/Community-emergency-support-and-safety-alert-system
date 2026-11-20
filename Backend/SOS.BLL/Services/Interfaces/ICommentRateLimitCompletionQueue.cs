using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.BLL.Services.Interfaces;

public interface ICommentRateLimitCompletionQueue
{
    ValueTask EnqueueAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default);
}
