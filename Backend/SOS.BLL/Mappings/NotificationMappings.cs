using SOS.BLL.DTOs.Notifications;
using SOS.DAL.Entities;
using SOS.Shared.Constants;

namespace SOS.BLL.Mappings;

internal static class NotificationMappings
{
    public static NotificationDetailResponse ToDetailResponse(
        this NotificationRecipient recipient,
        DateTime utcNow,
        SafetyCircleJoinRequestDetailResponse? safetyCircleRequest = null,
        SafetyCircleRemovalDetailResponse? safetyCircleRemoval = null)
    {
        var notification = recipient.Notification;
        var sender = GetSender(notification);
        return new NotificationDetailResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Content = notification.Content,
            SenderName = sender.Name,
            SenderRole = sender.Role,
            SenderActorId = notification.CreatedByAppUserId ?? notification.CreatedByStaffId,
            SenderActorCode = notification.CreatedByAppUser?.ConnectionCode
                ?? notification.CreatedByStaff?.StaffCode,
            CreatedAt = notification.CreatedAt,
            ReceivedAt = recipient.DeliveredAt ?? notification.SentAt ?? notification.CreatedAt,
            IsRead = recipient.ReadAt is not null,
            ReadAt = recipient.ReadAt,
            TargetType = notification.TargetType,
            TargetId = notification.TargetId,
            ExpiresAt = notification.ExpiresAt,
            IsExpired = notification.ExpiresAt <= utcNow,
            SafetyCircleRequest = safetyCircleRequest,
            SafetyCircleRemoval = safetyCircleRemoval
        };
    }

    public static NotificationResponse ToListResponse(this NotificationRecipient recipient)
    {
        var notification = recipient.Notification;
        var sender = GetSender(notification);
        var summary = notification.Content.Length > 160
            ? notification.Content[..160].TrimEnd() + "…"
            : notification.Content;
        return new NotificationResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Summary = summary,
            SenderName = sender.Name,
            SenderRole = sender.Role,
            TargetType = notification.TargetType,
            TargetId = notification.TargetId,
            CreatedAt = notification.CreatedAt,
            ReceivedAt = recipient.DeliveredAt ?? notification.SentAt ?? notification.CreatedAt,
            IsRead = recipient.ReadAt is not null,
            ReadAt = recipient.ReadAt
        };
    }

    public static NotificationResponse ToQueuedResponse(this Notification notification)
    {
        var sender = GetSender(notification);
        return new NotificationResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Summary = notification.Content,
            SenderName = sender.Name,
            SenderRole = sender.Role,
            TargetType = notification.TargetType,
            TargetId = notification.TargetId,
            CreatedAt = notification.CreatedAt,
            IsRead = false
        };
    }

    public static CreatedNotificationResponse ToCreatedResponse(this Notification notification) => new()
    {
        NotificationId = notification.NotificationId,
        NotificationType = notification.NotificationType,
        Title = notification.Title,
        Content = notification.Content,
        SenderName = GetSender(notification).Name,
        SenderRole = GetSender(notification).Role,
        LifecycleStatus = notification.LifecycleStatus,
        SendingType = notification.ScheduledAt.HasValue ? "scheduled" : "immediate",
        TargetAudiences = notification.TargetAudiences,
        RecipientScope = notification.RecipientScope,
        ProvinceCode = notification.ProvinceCode,
        CommuneCode = notification.CommuneCode,
        CreatedAt = notification.CreatedAt,
        ScheduledAt = notification.ScheduledAt,
        ProcessingStartedAt = notification.ProcessingStartedAt,
        SentAt = notification.SentAt,
        FailedAt = notification.FailedAt,
        FailureReason = notification.FailureReason,
        RecipientCount = notification.NotificationRecipients.Count,
        CanEdit = notification.LifecycleStatus == "scheduled" && notification.ProcessingStartedAt is null
    };

    private static (string Name, string Role) GetSender(Notification notification)
    {
        if (notification.NotificationType is NotificationConstants.SosAlertType or
            NotificationConstants.AdditionalRescueSupportType)
            return ("Community SOS", "System");
        if (notification.CreatedByStaff is Staff staff)
            return (staff.FullName, staff.Position);
        if (notification.CreatedByAppUser is AppUser user)
            return (user.FullName, user.UserType);
        return (notification.NotificationType == "report_penalty" ? "System" : "Community SOS", "System");
    }
}
