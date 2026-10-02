using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Notifications;

namespace SOS.API.Hubs;

public sealed class NotificationRealtimePublisher : INotificationRealtimePublisher
{
    private readonly IHubContext<SafetyAlertHub> _hubContext;

    public NotificationRealtimePublisher(IHubContext<SafetyAlertHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task PublishToUserAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default)
    {
        return _hubContext.Clients
            .Group(SafetyAlertHub.UserGroup(recipientUserId))
            .SendAsync(NotificationConstants.ReceivedEvent, notification, cancellationToken);
    }
}
