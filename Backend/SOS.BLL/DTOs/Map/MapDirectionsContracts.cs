namespace SOS.BLL.DTOs.Map;

public sealed record MapDirectionsRequest(
    double OriginLatitude,
    double OriginLongitude,
    double DestinationLatitude,
    double DestinationLongitude,
    string Profile = "driving");

public sealed record MapDirectionGeometryResponse(string Type, double[][] Coordinates);

public sealed record MapDirectionStepResponse(
    string Instruction,
    string ManeuverType,
    string? ManeuverModifier,
    string RoadName,
    double Latitude,
    double Longitude,
    double DistanceMeters,
    double DurationSeconds);

public sealed record MapDirectionsResponse(
    string Profile,
    MapDirectionGeometryResponse Geometry,
    double DistanceMeters,
    double DurationSeconds,
    DateTimeOffset EstimatedArrivalAt,
    IReadOnlyList<MapDirectionStepResponse> Steps);

public sealed record RouteRiskWarningResponse(
    string Type,
    Guid TargetId,
    string Name,
    string Severity,
    string Message,
    double? DistanceMeters,
    double? OverlapMeters,
    double ScoreContribution);

public sealed record RouteRiskAssessmentResponse(
    double RiskScore,
    string RiskLevel,
    string ScoringVersion,
    DateTimeOffset AssessedAt,
    IReadOnlyList<RouteRiskWarningResponse> Warnings);

public sealed record SafeMapRouteResponse(
    string RouteId,
    bool IsRecommended,
    MapDirectionsResponse Route,
    RouteRiskAssessmentResponse RiskAssessment,
    double AdditionalDurationSeconds,
    double AdditionalDistanceMeters);

public sealed record SafeMapDirectionsResponse(
    string RecommendedRouteId,
    string RecommendationReason,
    IReadOnlyList<SafeMapRouteResponse> Routes);
