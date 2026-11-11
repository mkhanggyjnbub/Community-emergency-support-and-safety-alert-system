namespace SOS.DAL.Repositories.Models;

public sealed record RouteRiskCoordinateData(double Latitude, double Longitude);

public sealed record RouteRiskHazardData(
    string Type,
    Guid TargetId,
    string Name,
    string RiskLevel,
    double DistanceMeters,
    double OverlapMeters);
