namespace SOS.DAL.Repositories.Models;

public sealed record CheckpointData(
    Guid CheckpointId,
    Guid? ClientRequestId,
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status,
    string? ImageFileName,
    Guid? ImageOwnerId,
    Guid? CreatedByAppUserId,
    Guid? CreatedByStaffId,
    Guid? ReviewedByStaffId,
    string? CreatedBy,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record CreateCheckpointData(
    Guid CheckpointId,
    Guid? ClientRequestId,
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status,
    string? ImageFileName,
    Guid? ImageOwnerId,
    Guid? CreatedByAppUserId,
    Guid? CreatedByStaffId,
    Guid? ReviewedByStaffId,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record UpdateCheckpointData(
    Guid CheckpointId,
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status,
    Guid? ReviewedByStaffId,
    string? ReplacementImageFileName,
    Guid? ReplacementImageOwnerId,
    DateTime UpdatedAt);

public sealed record CheckpointUpdateResult(
    CheckpointData Checkpoint,
    bool WasPublic,
    string? PreviousImageFileName,
    Guid? PreviousImageOwnerId);

public sealed record CheckpointDeleteResult(
    bool WasPublic,
    string? ImageFileName,
    Guid? ImageOwnerId);
