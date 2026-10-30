namespace SOS.BLL.DTOs.Notifications;

public sealed class NotificationResponse
{
    public required Guid NotificationId { get; init; }
    public required string NotificationType { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required bool IsRead { get; init; }
    public DateTime? ReadAt { get; init; }
}

public sealed record UserNotificationDelivery(
    Guid RecipientUserId,
    NotificationResponse Notification);

public sealed class NotificationDetailResponse
{
    public required Guid NotificationId { get; init; }
    public required string NotificationType { get; init; }
    public required string Title { get; init; }
    public required string Content { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required bool IsRead { get; init; }
    public DateTime? ReadAt { get; init; }
    public string? TargetType { get; init; }
    public Guid? TargetId { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public required bool IsExpired { get; init; }
}
