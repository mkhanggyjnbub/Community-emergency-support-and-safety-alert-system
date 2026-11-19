using System.Threading.Channels;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class CommentRateLimitCompletionQueue : ICommentRateLimitCompletionQueue
{
    private readonly Channel<PendingCommentRateLimitCompletion> _items =
        Channel.CreateUnbounded<PendingCommentRateLimitCompletion>(new UnboundedChannelOptions
        {
            SingleReader = false,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });

    public ValueTask EnqueueAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default) =>
        _items.Writer.WriteAsync(new(reservation, DateTimeOffset.UtcNow), cancellationToken);

    internal IAsyncEnumerable<PendingCommentRateLimitCompletion> ReadAllAsync(
        CancellationToken cancellationToken) => _items.Reader.ReadAllAsync(cancellationToken);
}

internal sealed record PendingCommentRateLimitCompletion(
    CommentRateLimitReservation Reservation,
    DateTimeOffset EnqueuedAt);
