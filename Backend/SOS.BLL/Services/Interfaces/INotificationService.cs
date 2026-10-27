using SOS.BLL.DTOs.Notifications;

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

    Task<NotificationResponse> QueueSafetyCircleRequestResultAsync(
        Guid ownerUserId, Guid requesterId, Guid circleMemberId, bool approved,
        CancellationToken cancellationToken = default);

    Task PublishSafetyCircleRequestAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default);

    Task NotifySosAsync(
        Guid requesterId, string requesterName, string? requesterPhoneNumber,
        string sosContent, Guid sosRequestId,
        bool notifySupportersAndDispatchers,
        bool notifySafetyCircle,
        CancellationToken cancellationToken = default);
}
