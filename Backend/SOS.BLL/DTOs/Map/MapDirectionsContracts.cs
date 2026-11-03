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
