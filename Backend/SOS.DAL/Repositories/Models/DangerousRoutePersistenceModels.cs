namespace SOS.DAL.Repositories.Models;

public sealed record DangerousRoutePointData(double Latitude, double Longitude);

public sealed record DangerousRouteData(
    Guid RouteId,
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    IReadOnlyList<DangerousRoutePointData> PathCoordinates,
    string RiskLevel,
    string Status,
    Guid? CreatedByAppUserId,
    Guid? CreatedByStaffId,
    Guid? ReviewedByStaffId,
    string? ImageFileName,
    Guid? ImageOwnerId,
    string? CreatedBy,
    string? PendingChangeType,
    string? PendingChangeStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null,
    string Visibility = "public")
{
    public string? CreatorAvatarUrl { get; init; }
    public string? CreatorRole { get; init; }
}

public sealed record CreateDangerousRouteData(
    Guid RouteId,
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    IReadOnlyList<DangerousRoutePointData> PathCoordinates,
    string RiskLevel,
    string Status,
    Guid? CreatedByAppUserId,
    Guid? CreatedByStaffId,
    Guid? ReviewedByStaffId,
    string? ImageFileName,
    Guid? ImageOwnerId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null,
    string Visibility = "public");

public sealed record UpdateDangerousRouteData(
    Guid RouteId,
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    IReadOnlyList<DangerousRoutePointData> PathCoordinates,
    string RiskLevel,
    string Status,
    Guid? ReviewedByStaffId,
    string? ReplacementImageFileName,
    Guid? ReplacementImageOwnerId,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null,
    string Visibility = "public");

public sealed record DangerousRouteUpdateResult(
    DangerousRouteData Route,
    bool WasPublic,
    string? PreviousImageFileName,
    Guid? PreviousImageOwnerId);

public sealed record DangerousRouteDeleteResult(
    bool WasPublic,
    string? ImageFileName,
    Guid? ImageOwnerId);

public sealed record CreateDangerousRouteChangeRequestData(
    Guid ChangeRequestId,
    Guid RouteId,
    Guid RequestedByAppUserId,
    string RequestType,
    string? ProposedRouteName,
    string? ProposedDescription,
    double? ProposedStartLatitude,
    double? ProposedStartLongitude,
    double? ProposedEndLatitude,
    double? ProposedEndLongitude,
    IReadOnlyList<DangerousRoutePointData>? ProposedPathCoordinates,
    string? ProposedRiskLevel,
    DateTime CreatedAt,
    DateTime? ProposedExpiresAt = null,
    string? ProposedVisibility = null);

public sealed record DangerousRouteChangeRequestData(
    Guid ChangeRequestId,
    Guid RouteId,
    Guid RequestedByAppUserId,
    string RequestedBy,
    string RequestType,
    string Status,
    string? ProposedRouteName,
    string? ProposedDescription,
    double? ProposedStartLatitude,
    double? ProposedStartLongitude,
    double? ProposedEndLatitude,
    double? ProposedEndLongitude,
    IReadOnlyList<DangerousRoutePointData>? ProposedPathCoordinates,
    string? ProposedRiskLevel,
    string? ReviewNote,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    DangerousRouteData Route,
    DateTime? ProposedExpiresAt = null,
    string? ProposedVisibility = null);

public sealed record DangerousRouteChangeReviewResult(
    DangerousRouteChangeRequestData Request,
    DangerousRouteData Route,
    bool WasPublic);
