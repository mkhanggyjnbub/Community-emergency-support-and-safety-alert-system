namespace SOS.DAL.ExternalServices.Models;

public sealed record MapDirectionCoordinateData(double Latitude, double Longitude);

public sealed record MapDirectionStepData(
    string Instruction,
    string ManeuverType,
    string? ManeuverModifier,
    string RoadName,
    MapDirectionCoordinateData Position,
    double DistanceMeters,
    double DurationSeconds);

public sealed record MapDirectionData(
    IReadOnlyList<MapDirectionCoordinateData> Coordinates,
    double DistanceMeters,
    double DurationSeconds,
    IReadOnlyList<MapDirectionStepData> Steps);
