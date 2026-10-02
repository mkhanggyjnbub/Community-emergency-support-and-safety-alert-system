using Microsoft.Extensions.Logging;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Notifications;

namespace SOS.BLL.Services.Implementations;

public sealed class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly INotificationRealtimePublisher _realtimePublisher;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        INotificationRepository notificationRepository,
        INotificationRealtimePublisher realtimePublisher,
        ILogger<NotificationService> logger)
    {
        _notificationRepository = notificationRepository;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    public async Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
        Guid actorId, string loginType, CancellationToken cancellationToken = default)
    {
        var isStaff = ValidateActor(actorId, loginType);
        var recipients = await _notificationRepository.GetNotificationsByRecipientAsync(
            actorId, isStaff, cancellationToken);
        return recipients.Select(ToListResponse).ToList();
    }

    public async Task<NotificationDetailResponse?> GetNotificationDetailAsync(
        Guid notificationId, Guid actorId, string loginType,
        CancellationToken cancellationToken = default)
    {
        if (notificationId == Guid.Empty)
            throw new ArgumentException(null, nameof(notificationId));

        var isStaff = ValidateActor(actorId, loginType);
        var recipient = await _notificationRepository.GetRecipientNotificationAsync(
            notificationId, actorId, isStaff, cancellationToken);
        if (recipient is null) return null;

        if (recipient.ReadAt is null)
        {
            recipient.ReadAt = DateTime.UtcNow;
            await _notificationRepository.SaveChangesAsync(cancellationToken);
        }

        var notification = recipient.Notification;
        return new NotificationDetailResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Content = notification.Content,
            CreatedAt = notification.CreatedAt,
            IsRead = true,
            ReadAt = recipient.ReadAt,
            TargetType = notification.TargetType,
            TargetId = notification.TargetId,
            ExpiresAt = notification.ExpiresAt,
            IsExpired = notification.ExpiresAt <= DateTime.UtcNow
        };
    }

    public async Task<NotificationResponse> QueueSafetyCircleRequestAsync(
        Guid requesterId, Guid ownerUserId, Guid circleMemberId,
        CancellationToken cancellationToken = default)
    {
        if (requesterId == Guid.Empty || ownerUserId == Guid.Empty || circleMemberId == Guid.Empty)
            throw new ArgumentException("Notification context is invalid.");

        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = requesterId,
            NotificationType = NotificationConstants.SafetyCircleRequestType,
            Title = "Safety Circle request",
            Content = "Someone requested to join your Safety Circle. Review the pending request in Safety Circle.",
            TargetType = NotificationConstants.SafetyCircleMemberTarget,
            TargetId = circleMemberId,
            CreatedAt = DateTime.UtcNow,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = ownerUserId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        return new NotificationResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Summary = notification.Content,
            CreatedAt = notification.CreatedAt,
            IsRead = false
        };
    }

    public async Task PublishSafetyCircleRequestAsync(
        Guid ownerUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _realtimePublisher.PublishToUserAsync(
                ownerUserId, notification, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception,
                "Realtime notification {NotificationId} could not be delivered to {RecipientId}.",
                notification.NotificationId, ownerUserId);
        }
    }

    private static bool ValidateActor(Guid actorId, string loginType)
    {
        if (actorId == Guid.Empty) throw new ArgumentException(null, nameof(actorId));
        return loginType switch
        {
            AuthConstants.UserLoginType => false,
            AuthConstants.StaffLoginType => true,
            _ => throw new ArgumentException(null, nameof(loginType))
        };
    }

    private static NotificationResponse ToListResponse(NotificationRecipient recipient)
    {
        var notification = recipient.Notification;
        var summary = notification.Content.Length > 160
            ? notification.Content[..160].TrimEnd() + "…"
            : notification.Content;
        return new NotificationResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Summary = summary,
            CreatedAt = notification.CreatedAt,
            IsRead = recipient.ReadAt is not null,
            ReadAt = recipient.ReadAt
        };
    }
}
