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
