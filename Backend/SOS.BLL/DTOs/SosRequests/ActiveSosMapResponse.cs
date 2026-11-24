namespace SOS.BLL.DTOs.SosRequests;

public sealed class ActiveSosMapResponse
{
    public required Guid SosRequestId { get; init; }

    public required Guid RequesterUserId { get; init; }

    public required string RequesterName { get; init; }

    public string? RequesterPhoneNumber { get; init; }

    public string? RequesterAvatarUrl { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    public decimal? LocationAccuracyM { get; init; }

    public required DateTimeOffset LocationCapturedAt { get; init; }

    public required string DangerLevel { get; init; }

    public required string Status { get; init; }

    public string ProgressStage { get; init; } = "triggered";

    public int AcceptedSupporterCount { get; init; }

    public required DateTimeOffset TriggeredAt { get; init; }
}
