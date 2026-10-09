using SOS.BLL.DTOs.Notifications;

namespace SOS.BLL.Services.Interfaces;

public interface INotificationRealtimePublisher
{
    Task PublishToUserAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default);

    Task PublishToStaffAsync(
        Guid recipientStaffId, NotificationResponse notification,
        CancellationToken cancellationToken = default);
}
