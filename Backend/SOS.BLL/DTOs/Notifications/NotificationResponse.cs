namespace SOS.BLL.DTOs.Notifications;

public sealed class NotificationResponse
{
    public required Guid NotificationId { get; init; }
    public required string NotificationType { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public string SenderName { get; init; } = "Community SOS";
    public string SenderRole { get; init; } = "System";
    public string? TargetType { get; init; }
    public Guid? TargetId { get; init; }
    public required DateTime CreatedAt { get; init; }
    public DateTime? ReceivedAt { get; init; }
    public required bool IsRead { get; init; }
    public DateTime? ReadAt { get; init; }
}

public sealed record ReceivedNotificationQuery
{
    public string? Search { get; init; }
    public string? ReadStatus { get; init; }
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public string? SenderActor { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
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
    public string SenderName { get; init; } = "Community SOS";
    public string SenderRole { get; init; } = "System";
    public Guid? SenderActorId { get; init; }
    public string? SenderActorCode { get; init; }
    public required DateTime CreatedAt { get; init; }
    public DateTime? ReceivedAt { get; init; }
    public required bool IsRead { get; init; }
    public DateTime? ReadAt { get; init; }
    public string? TargetType { get; init; }
    public Guid? TargetId { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public required bool IsExpired { get; init; }
    public RestorationHistoryResponse? RestorationHistory { get; set; }
    public SafetyCircleJoinRequestDetailResponse? SafetyCircleRequest { get; init; }
    public SafetyCircleRemovalDetailResponse? SafetyCircleRemoval { get; init; }
}

public sealed class SafetyCircleRemovalDetailResponse
{
    public required string FullName { get; init; }
    public string? Gender { get; init; }
    public int? Age { get; init; }
    public string? PhoneNumber { get; init; }
    public string? AvatarUrl { get; init; }
    public required DateTime RemovedAt { get; init; }
}

public sealed class SafetyCircleJoinRequestDetailResponse
{
    public required Guid CircleMemberId { get; init; }
    public required string FullName { get; init; }
    public string? Gender { get; init; }
    public int? Age { get; init; }
    public string? PhoneNumber { get; init; }
    public string? AvatarUrl { get; init; }
    public required string Status { get; init; }
    public required bool CanReview { get; init; }
}

public sealed record RestorationHistoryResponse(Guid HistoryId, int PointDelta, int BalanceAfter,
    string Reason, DateTime CreatedAt, string? RestoreRequestStatus);
