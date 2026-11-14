namespace SOS.BLL.DTOs.SosRequests;

public sealed class SosTrackingResponse
{
    public required Guid SosRequestId { get; init; }
    public required Guid RequesterUserId { get; init; }
    public required string RequesterName { get; init; }
    public string? RequesterPhoneNumber { get; init; }
    public string? RequesterAvatarUrl { get; init; }
    public required string Message { get; init; }
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    public decimal? LocationAccuracyM { get; init; }
    public required DateTimeOffset LocationCapturedAt { get; init; }
    public required string DangerLevel { get; init; }
    public required string Status { get; init; }
    public required DateTimeOffset TriggeredAt { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
    public int AcceptedSupporterCount { get; init; }
    public required IReadOnlyList<SosTrackingSupporterResponse> Supporters { get; init; }
}

public sealed class SosTrackingSupporterResponse
{
    public required Guid RescueRequestId { get; init; }
    public required Guid SupporterUserId { get; init; }
    public required string SupporterName { get; init; }
    public string? SupporterAvatarUrl { get; init; }
    public string? SupporterPhoneNumber { get; init; }
    public required string Status { get; init; }
    public required DateTimeOffset AssignedAt { get; init; }
    public DateTimeOffset? RespondedAt { get; init; }
    public DateTimeOffset? CompletionSubmittedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public DateTimeOffset? ReviewedAt { get; init; }
    public string? CancelReason { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public DateTimeOffset? LocationCapturedAt { get; init; }
}
