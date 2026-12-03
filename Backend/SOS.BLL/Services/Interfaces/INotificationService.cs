using SOS.BLL.DTOs.Notifications;

namespace SOS.BLL.Services.Interfaces;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
        Guid actorId, string loginType, CancellationToken cancellationToken = default);

    Task<NotificationPageResponse<NotificationResponse>> SearchReceivedNotificationsAsync(
        Guid staffId, ReceivedNotificationQuery query,
        CancellationToken cancellationToken = default);

    Task<NotificationDetailResponse?> GetNotificationDetailAsync(
        Guid notificationId, Guid actorId, string loginType,
        CancellationToken cancellationToken = default);

    Task DeleteNotificationAsync(
        Guid notificationId, Guid actorId, string loginType,
        CancellationToken cancellationToken = default);

    Task<CreatedNotificationResponse> CreateManagedNotificationAsync(
        Guid staffId, CreateNotificationRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CreatedNotificationResponse>> GetCreatedNotificationsAsync(
        Guid staffId, CancellationToken cancellationToken = default);

    Task<NotificationPageResponse<CreatedNotificationResponse>> SearchCreatedNotificationsAsync(
        Guid staffId, CreatedNotificationQuery query,
        CancellationToken cancellationToken = default);

    Task<CreatedNotificationResponse?> GetCreatedNotificationAsync(
        Guid notificationId, Guid staffId, CancellationToken cancellationToken = default);

    Task DeleteCreatedNotificationAsync(
        Guid notificationId, Guid staffId, CancellationToken cancellationToken = default);

    Task<CreatedNotificationResponse> UpdateScheduledNotificationAsync(
        Guid notificationId, Guid staffId, UpdateScheduledNotificationRequest request,
        CancellationToken cancellationToken = default);

    Task RegisterPushTokenAsync(Guid actorId, string loginType, Guid sessionId,
        RegisterPushTokenRequest request, CancellationToken cancellationToken = default);
    Task UnregisterPushTokenAsync(Guid actorId, string loginType, Guid sessionId,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task ProcessDueScheduledNotificationsAsync(CancellationToken cancellationToken = default);

    Task<NotificationResponse> QueueSafetyCircleRequestAsync(
        Guid requesterId, Guid ownerUserId, Guid circleMemberId,
        CancellationToken cancellationToken = default);

    Task<NotificationResponse> QueueSafetyCircleRequestResultAsync(
        Guid ownerUserId, Guid requesterId, Guid circleMemberId, bool approved,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserNotificationDelivery>> QueueSafetyCircleMemberJoinedAsync(
        Guid ownerUserId, Guid memberUserId, Guid circleMemberId,
        string memberName, string circleName,
        CancellationToken cancellationToken = default);

    Task<NotificationResponse> QueueSafetyCircleMemberRemovedAsync(
        Guid ownerUserId, Guid removedUserId, Guid circleMemberId,
        string ownerName, string circleName, DateTime removedAt,
        CancellationToken cancellationToken = default);

    Task PublishUserNotificationAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default);

    Task NotifySosAsync(
        Guid requesterId, string requesterName, string? requesterPhoneNumber,
        string sosContent, Guid sosRequestId,
        bool notifySupportersAndDispatchers,
        bool notifySafetyCircle,
        CancellationToken cancellationToken = default);

    Task QueueRescueAcceptedAsync(
        Guid requesterId, Guid supporterId, string supporterName,
        Guid sosRequestId, Guid rescueRequestId,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task QueueRescueCancelledAsync(
        Guid requesterId, Guid supporterId, string supporterName,
        Guid sosRequestId, Guid rescueRequestId, string reason,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task QueueAdditionalRescueAcceptedAsync(
        Guid requestingSupporterId,
        Guid acceptedSupporterId,
        string acceptedSupporterName,
        Guid sosRequestId,
        Guid rescueRequestId,
        Guid additionalRescueRequestId,
        int acceptedCount,
        int requestedCount,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task QueueSosClosedAsync(
        Guid requesterId, Guid sosRequestId, string reasonCode, string reason,
        IReadOnlyCollection<Guid>? activeSupporterIds = null,
        CancellationToken cancellationToken = default) => Task.CompletedTask;
}
