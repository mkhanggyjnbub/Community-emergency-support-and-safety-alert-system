namespace SOS.Shared.Contracts.Map;

public sealed record CreateCheckpointRequest(
    Guid ClientRequestId,
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    double CurrentLatitude,
    double CurrentLongitude,
    string RiskLevel);

public sealed record CreateManagedCheckpointRequest(
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status);

public sealed record UpdateCheckpointRequest(
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status);

public sealed record CheckpointResponse(
    Guid CheckpointId,
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status,
    string? ImageUrl,
    string? CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CheckpointImageResponse(byte[] Bytes, string ContentType);
