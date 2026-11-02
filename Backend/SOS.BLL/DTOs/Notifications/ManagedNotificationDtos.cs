namespace SOS.BLL.DTOs.Notifications;

public record CreateNotificationRequest
{
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public IReadOnlyList<string> TargetAudiences { get; init; } = [];
    public string RecipientScope { get; init; } = "all";
    public string? ProvinceCode { get; init; }
    public string? CommuneCode { get; init; }
    public DateTime? ScheduledAt { get; init; }
}

public sealed record UpdateScheduledNotificationRequest : CreateNotificationRequest;

public sealed record RegisterPushTokenRequest
{
    public string Token { get; init; } = string.Empty;
}

public sealed class CreatedNotificationResponse
{
    public required Guid NotificationId { get; init; }
    public required string NotificationType { get; init; }
    public required string Title { get; init; }
    public required string Content { get; init; }
    public required string SenderName { get; init; }
    public required string SenderRole { get; init; }
    public required string LifecycleStatus { get; init; }
    public required IReadOnlyList<string> TargetAudiences { get; init; }
    public required string RecipientScope { get; init; }
    public string? ProvinceCode { get; init; }
    public string? CommuneCode { get; init; }
    public required DateTime CreatedAt { get; init; }
    public DateTime? ScheduledAt { get; init; }
    public DateTime? ProcessingStartedAt { get; init; }
    public DateTime? SentAt { get; init; }
    public DateTime? FailedAt { get; init; }
    public string? FailureReason { get; init; }
    public required int RecipientCount { get; init; }
    public required bool CanEdit { get; init; }
}

