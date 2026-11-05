namespace SOS.BLL.DTOs.Rescue;

public sealed record AvailableRescueResponse(
    Guid SosRequestId,
    Guid RequesterUserId,
    string RequesterName,
    double Latitude,
    double Longitude,
    decimal? LocationAccuracyM,
    DateTimeOffset LocationCapturedAt,
    string DangerLevel,
    string SosStatus,
    DateTimeOffset TriggeredAt,
    Guid? RescueRequestId,
    string? SupportStatus);

public sealed record AcceptRescueResponse(
    Guid RescueRequestId,
    Guid SosRequestId,
    string Status,
    DateTimeOffset RespondedAt);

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
