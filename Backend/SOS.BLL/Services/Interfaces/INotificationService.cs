using SOS.Shared.Contracts.Notifications;

namespace SOS.BLL.Services.Interfaces;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
        Guid actorId, string loginType, CancellationToken cancellationToken = default);

    Task<NotificationDetailResponse?> GetNotificationDetailAsync(
        Guid notificationId, Guid actorId, string loginType,
        CancellationToken cancellationToken = default);

    Task<NotificationResponse> QueueSafetyCircleRequestAsync(
        Guid requesterId, Guid ownerUserId, Guid circleMemberId,
        CancellationToken cancellationToken = default);

    Task PublishSafetyCircleRequestAsync(
        Guid ownerUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default);
}
