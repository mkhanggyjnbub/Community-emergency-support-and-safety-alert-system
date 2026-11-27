namespace SOS.DAL.Repositories.Models;

public sealed record DangerZonePointData(double Latitude, double Longitude);

public sealed record DangerZoneData(
    Guid ZoneId,
    string ZoneName,
    string? Description,
    IReadOnlyList<DangerZonePointData> Boundary,
    string RiskLevel,
    string Status,
    Guid? CreatedByStaffId,
    string? CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null)
{
    public string? CreatorAvatarUrl { get; init; }
    public string? CreatorRole { get; init; }
}

public sealed record SaveDangerZoneData(
    Guid ZoneId,
    string ZoneName,
    string? Description,
    IReadOnlyList<DangerZonePointData> Boundary,
    string RiskLevel,
    string Status,
    Guid CreatedByStaffId,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null);
