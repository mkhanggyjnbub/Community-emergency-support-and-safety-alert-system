using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Notifications;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.API.Hubs;

public sealed class NotificationRealtimePublisher : INotificationRealtimePublisher
{
    private readonly IHubContext<SafetyAlertHub> _hubContext;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _time;
    private readonly ILogger<NotificationRealtimePublisher> _logger;

    public NotificationRealtimePublisher(IHubContext<SafetyAlertHub> hubContext,
        IServiceScopeFactory scopeFactory, TimeProvider time, ILogger<NotificationRealtimePublisher> logger)
    {
        _hubContext = hubContext;
        _scopeFactory = scopeFactory;
        _time = time;
        _logger = logger;
    }

    public Task PublishToUserAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default)
    {
        return _hubContext.Clients
            .Group(SafetyAlertHub.UserGroup(recipientUserId))
            .SendAsync(NotificationConstants.ReceivedEvent, notification, cancellationToken);
    }

    public Task PublishToStaffAsync(
        Guid recipientStaffId, NotificationResponse notification,
        CancellationToken cancellationToken = default)
    {
        return Task.WhenAll(
            _hubContext.Clients.Group(SafetyAlertHub.StaffGroup(recipientStaffId))
                .SendAsync(NotificationConstants.ReceivedEvent, notification, cancellationToken),
            PushToStaffAsync(recipientStaffId, notification.NotificationId, cancellationToken));
    }

    private async Task PushToStaffAsync(Guid staffId, Guid notificationId, CancellationToken cancellationToken)
    {
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ILoginDeviceRepository>();
            var tokens = await repository.GetActiveStaffPushTokensAsync(
                staffId, _time.GetUtcNow().UtcDateTime, deadline.Token);
            if (tokens.Count > 0)
            {
                var push = scope.ServiceProvider.GetRequiredService<INotificationPushSender>();
                await push.SendStaffNotificationAsync(tokens, notificationId, deadline.Token);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Could not send Staff push notification {NotificationId}.", notificationId);
        }
    }
}
