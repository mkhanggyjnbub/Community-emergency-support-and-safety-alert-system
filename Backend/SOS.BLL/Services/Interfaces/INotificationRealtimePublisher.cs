using SOS.Shared.Contracts.Notifications;

namespace SOS.BLL.Services.Interfaces;

public interface INotificationRealtimePublisher
{
    Task PublishToUserAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default);
}
