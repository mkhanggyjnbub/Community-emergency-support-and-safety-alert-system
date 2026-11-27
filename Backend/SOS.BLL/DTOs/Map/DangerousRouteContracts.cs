namespace SOS.BLL.DTOs.Map;

public sealed record DangerousRoutePoint(double Latitude, double Longitude);

public sealed record CreateDangerousRouteRequest(
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    string RiskLevel = "unknown",
    IReadOnlyList<DangerousRoutePoint>? PathCoordinates = null,
    DateTime? ExpiresAt = null,
    string Visibility = "public",
    Guid? ClientRequestId = null,
    bool RequiresReview = false);

public sealed record CreateManagedDangerousRouteRequest(
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    string RiskLevel,
    string Status,
    IReadOnlyList<DangerousRoutePoint>? PathCoordinates = null,
    DateTime? ExpiresAt = null,
    string Visibility = "public");

public sealed record UpdateDangerousRouteRequest(
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    string RiskLevel,
    string Status,
    IReadOnlyList<DangerousRoutePoint>? PathCoordinates = null,
    DateTime? ExpiresAt = null,
    string Visibility = "public");

public sealed record DangerousRouteResponse(
    Guid RouteId,
    string RouteName,
    string? Description,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    IReadOnlyList<DangerousRoutePoint> PathCoordinates,
    string RiskLevel,
    string Status,
    string? ImageUrl,
    string? CreatedBy,
    bool IsOwnedByCurrentUser,
    string? PendingChangeType,
    string? PendingChangeStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ExpiresAt = null,
    string Visibility = "public",
    DateTime? VerificationEligibleAt = null)
{
    public string? CreatorAvatarUrl { get; init; }
    public string? CreatorRole { get; init; }
}

public sealed record CreateDangerousRouteChangeRequest(
    string RequestType,
    string? RouteName,
    string? Description,
    double? StartLatitude,
    double? StartLongitude,
    double? EndLatitude,
    double? EndLongitude,
    string? RiskLevel,
    IReadOnlyList<DangerousRoutePoint>? PathCoordinates = null,
    DateTime? ExpiresAt = null,
    string? Visibility = null);

public sealed record ReviewDangerousRouteChangeRequest(bool Approved, string? ReviewNote);

public sealed record DangerousRouteChangeRequestResponse(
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
    string? ProposedRiskLevel,
    string? ReviewNote,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    DateTime? ProposedExpiresAt,
    string? ProposedVisibility,
    DangerousRouteResponse Route);

public sealed record DangerousRouteModerationRequestResponse(
    Guid RequestId,
    string RequestType,
    string Status,
    string? RequestedBy,
    string? ProposedRouteName,
    string? ProposedDescription,
    double? ProposedStartLatitude,
    double? ProposedStartLongitude,
    double? ProposedEndLatitude,
    double? ProposedEndLongitude,
    string? ProposedRiskLevel,
    DateTime CreatedAt,
    DangerousRouteResponse Route);
