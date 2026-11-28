namespace SOS.BLL.DTOs.Map;

public sealed record CreateCheckpointRequest(
    Guid ClientRequestId,
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    double CurrentLatitude,
    double CurrentLongitude,
    string RiskLevel,
    string Visibility = "public",
    DateTime? ExpiresAt = null,
    bool RequiresReview = false);

public sealed record CreateManagedCheckpointRequest(
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status,
    string Visibility = "public",
    DateTime? ExpiresAt = null);

public sealed record UpdateCheckpointRequest(
    string CheckpointName,
    string? Description,
    double Latitude,
    double Longitude,
    string RiskLevel,
    string Status,
    string Visibility = "public",
    DateTime? ExpiresAt = null);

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
    bool IsOwnedByCurrentUser,
    string? PendingChangeType,
    string? PendingChangeStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string Visibility = "public",
    DateTime? ExpiresAt = null,
    DateTime? VerificationEligibleAt = null)
{
    public string? CreatorAvatarUrl { get; init; }
    public string? CreatorRole { get; init; }
}

public sealed record CreateCheckpointChangeRequest(
    string RequestType,
    string? CheckpointName,
    string? Description,
    double? Latitude,
    double? Longitude,
    string? RiskLevel,
    string? Visibility = null,
    DateTime? ExpiresAt = null);

public sealed record ReviewCheckpointChangeRequest(
    bool Approved,
    string? ReviewNote);

public sealed record CheckpointChangeRequestResponse(
    Guid ChangeRequestId,
    string RequestType,
    string Status,
    string RequestedBy,
    string? ProposedCheckpointName,
    string? ProposedDescription,
    double? ProposedLatitude,
    double? ProposedLongitude,
    string? ProposedRiskLevel,
    string? ProposedImageUrl,
    string? ReviewNote,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ReviewedAt,
    string? ProposedVisibility,
    DateTime? ProposedExpiresAt,
    CheckpointResponse Checkpoint);

public sealed record CheckpointImageResponse(byte[] Bytes, string ContentType);
