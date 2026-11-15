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
    public required IReadOnlyList<SosTrackingAdditionalRescueResponse> AdditionalRescueRequests { get; init; }
    public SosCompletionConfirmationResponse? CompletionConfirmation { get; init; }
}

public sealed record SosCompletionConfirmationResponse(
    Guid ConfirmationId,
    Guid InitiatedByRescueRequestId,
    int AttemptNumber,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RespondedAt,
    string? ContinueReason,
    string? ContinueDescription,
    string? ContinueEvidenceUrl);

public sealed class ContinueSosSupportRequest
{
    public required string Reason { get; init; }
    public string? Description { get; init; }
    public Stream? Image { get; init; }
    public string? ImageFileName { get; init; }
    public string? ImageContentType { get; init; }
    public long? ImageSizeBytes { get; init; }
}

public sealed record SosCompletionDecisionResponse(
    Guid ConfirmationId,
    Guid SosRequestId,
    string SosStatus,
    string Outcome,
    DateTimeOffset RespondedAt,
    bool AutoClosed);

public sealed class SosTrackingSupporterResponse
{
    public required Guid RescueRequestId { get; init; }
    public required Guid SupporterUserId { get; init; }
    public Guid? AdditionalRescueRequestId { get; init; }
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

public sealed class SosTrackingAdditionalRescueResponse
{
    public required Guid AdditionalRescueRequestId { get; init; }
    public required Guid RequestingRescueRequestId { get; init; }
    public required Guid RequestingSupporterUserId { get; init; }
    public required string Reason { get; init; }
    public int RequestedSupporterCount { get; init; }
    public int AcceptedSupporterCount { get; init; }
    public required string Status { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? FulfilledAt { get; init; }
}
