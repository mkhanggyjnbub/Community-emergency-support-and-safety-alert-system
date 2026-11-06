namespace SOS.BLL.DTOs.Rescue;

public sealed record AvailableRescueResponse(
    Guid SosRequestId,
    string DangerLevel,
    string SosStatus,
    DateTimeOffset TriggeredAt,
    string DistanceBand,
    Guid? RescueRequestId,
    string? SupportStatus);

public sealed record RescueDetailResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    Guid RequesterUserId,
    string RequesterName,
    string? RequesterAvatarUrl,
    string Message,
    double Latitude,
    double Longitude,
    decimal? LocationAccuracyM,
    DateTimeOffset LocationCapturedAt,
    string DangerLevel,
    string SosStatus,
    string SupportStatus,
    DateTimeOffset TriggeredAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset? RespondedAt);

public sealed record AcceptRescueResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    string Status,
    DateTimeOffset RespondedAt);

public sealed record CreateAdditionalRescueRequest(string Audience);

public sealed record CreateAdditionalRescueResponse(
    Guid NotificationId,
    Guid RescueRequestId,
    Guid SosRequestId,
    string Audience,
    int SupporterRecipientCount,
    int DispatcherRecipientCount,
    DateTimeOffset RequestedAt);

public sealed record RescueHistoryItemResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    Guid RequesterUserId,
    string RequesterName,
    string? RequesterAvatarUrl,
    string Message,
    string DangerLevel,
    string SosStatus,
    string RescueStatus,
    double Latitude,
    double Longitude,
    DateTimeOffset TriggeredAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset? RespondedAt,
    DateTimeOffset? CompletedAt,
    string? CancelReason);

public sealed record RescueHistoryResponse(
    IReadOnlyList<RescueHistoryItemResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);
