namespace SOS.BLL.DTOs.Map;

public sealed record DangerZonePoint(double Latitude, double Longitude);

public sealed record DangerZoneResponse(
    Guid ZoneId,
    string ZoneName,
    string? Description,
    IReadOnlyList<DangerZonePoint> Boundary,
    string RiskLevel,
    string Status,
    string ImageUrl,
    string? CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null,
    DateTime? VerificationEligibleAt = null)
{
    public string? CreatorAvatarUrl { get; init; }
    public string? CreatorRole { get; init; }
}

public sealed record CreateDangerZoneRequest(
    string ZoneName,
    string? Description,
    IReadOnlyList<DangerZonePoint> Boundary,
    string RiskLevel,
    string Status = "pending",
    DateTime? ExpiresAt = null);

public sealed record UpdateDangerZoneRequest(
    string ZoneName,
    string? Description,
    IReadOnlyList<DangerZonePoint> Boundary,
    string RiskLevel,
    string Status,
    DateTime? ExpiresAt = null);
