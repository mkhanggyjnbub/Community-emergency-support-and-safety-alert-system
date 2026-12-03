using System.ComponentModel.DataAnnotations;

namespace SOS.BLL.DTOs.SosRequests;

public sealed class UpdateSosLocationRequest
{
    [Required, Range(-90, 90)]
    public double? Latitude { get; init; }

    [Required, Range(-180, 180)]
    public double? Longitude { get; init; }

    [Range(0, double.MaxValue)]
    public decimal? LocationAccuracyM { get; init; }

    [Required]
    public DateTimeOffset? LocationCapturedAt { get; init; }
}
