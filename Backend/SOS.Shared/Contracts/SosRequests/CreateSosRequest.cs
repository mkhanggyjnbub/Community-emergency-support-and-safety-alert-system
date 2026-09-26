using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace SOS.Shared.Contracts.SosRequests;

public sealed class CreateSosRequest
{
    public Guid ClientRequestId { get; init; }

    public Guid? RequesterUserId { get; init; }

    [Required]
    [MaxLength(2000)]
    public string MessageSnapshot { get; init; } = string.Empty;

    public JsonElement? SettingsSnapshot { get; init; }

    [Range(-90, 90)]
    public double Latitude { get; init; }

    [Range(-180, 180)]
    public double Longitude { get; init; }

    [Range(0, double.MaxValue)]
    public decimal? LocationAccuracyM { get; init; }

    public DateTimeOffset? LocationCapturedAt { get; init; }

    [Required]
    [RegularExpression("^(low|medium|high|critical)$")]
    public string DangerLevel { get; init; } = "high";

    public DateTimeOffset? TriggeredAt { get; init; }
}
