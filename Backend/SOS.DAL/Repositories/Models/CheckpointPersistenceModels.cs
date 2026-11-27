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
    string? PendingChangeType,
    string? PendingChangeStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string Visibility = "public",
    DateTime? ExpiresAt = null)
{
    public string? CreatorAvatarUrl { get; init; }
    public string? CreatorRole { get; init; }
}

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
    DateTime UpdatedAt,
    string Visibility = "public",
    DateTime? ExpiresAt = null);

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
    DateTime UpdatedAt,
    string Visibility = "public",
    DateTime? ExpiresAt = null);

public sealed record CheckpointUpdateResult(
    CheckpointData Checkpoint,
    bool WasPublic,
    string? PreviousImageFileName,
    Guid? PreviousImageOwnerId);

public sealed record CheckpointDeleteResult(
    bool WasPublic,
    Guid? OwnerUserId,
    string? ImageFileName,
    Guid? ImageOwnerId);

public sealed record CreateCheckpointChangeRequestData(
    Guid ChangeRequestId,
    Guid CheckpointId,
    Guid RequestedByAppUserId,
    string RequestType,
    string? ProposedCheckpointName,
    string? ProposedDescription,
    double? ProposedLatitude,
    double? ProposedLongitude,
    string? ProposedRiskLevel,
    string? ProposedImageFileName,
    Guid? ProposedImageOwnerId,
    DateTime CreatedAt,
    string? ProposedVisibility = null,
    DateTime? ProposedExpiresAt = null);

public sealed record CheckpointChangeRequestData(
    Guid ChangeRequestId,
    Guid CheckpointId,
    Guid RequestedByAppUserId,
    string RequestedBy,
    string RequestType,
    string Status,
    string? ProposedCheckpointName,
    string? ProposedDescription,
    double? ProposedLatitude,
    double? ProposedLongitude,
    string? ProposedRiskLevel,
    string? ProposedImageFileName,
    Guid? ProposedImageOwnerId,
    string? ReviewNote,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ReviewedAt,
    CheckpointData Checkpoint,
    string? ProposedVisibility = null,
    DateTime? ProposedExpiresAt = null);

public sealed record CheckpointChangeReviewResult(
    CheckpointChangeRequestData Request,
    CheckpointData Checkpoint,
    bool WasPublic,
    string? ReplacedImageFileName,
    Guid? ReplacedImageOwnerId,
    string? DiscardedImageFileName,
    Guid? DiscardedImageOwnerId);
