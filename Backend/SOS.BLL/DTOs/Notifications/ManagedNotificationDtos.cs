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
    public required string SendingType { get; init; }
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

public sealed record CreatedNotificationQuery
{
    public string? Search { get; init; }
    public string? SendingType { get; init; }
    public string? Status { get; init; }
    public string? DateType { get; init; }
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public string? RecipientActor { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

public sealed class NotificationPageResponse<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public required int TotalPages { get; init; }
}

