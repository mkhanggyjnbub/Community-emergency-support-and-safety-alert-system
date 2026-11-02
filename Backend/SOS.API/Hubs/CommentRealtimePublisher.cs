using Microsoft.AspNetCore.SignalR;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class CommentRealtimePublisher : ICommentRealtimePublisher
{
    public const string CreatedEvent = "CommentCreated";
    public const string DeletedEvent = "CommentDeleted";

    private readonly IHubContext<SafetyAlertHub> _hub;
    private readonly ILogger<CommentRealtimePublisher> _logger;

    public CommentRealtimePublisher(
        IHubContext<SafetyAlertHub> hub,
        ILogger<CommentRealtimePublisher> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task PublishCreatedAsync(
        CommentCreatedRealtimeEvent change,
        CancellationToken cancellationToken = default) =>
        SendAsync(CreatedEvent, change, change.TargetType, change.TargetId, change.CommentId, cancellationToken);

    public Task PublishDeletedAsync(
        CommentDeletedRealtimeEvent change,
        CancellationToken cancellationToken = default) =>
        SendAsync(DeletedEvent, change, change.TargetType, change.TargetId, change.CommentId, cancellationToken);

    private async Task SendAsync(
        string eventName,
        object change,
        string targetType,
        Guid targetId,
        Guid commentId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hub.Clients.Group(CommentRealtimeGroups.For(targetType, targetId))
                .SendAsync(eventName, change, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Could not publish {CommentEvent} for comment {CommentId} on {TargetType} {TargetId}.",
                eventName,
                commentId,
                targetType,
                targetId);
        }
    }
}
