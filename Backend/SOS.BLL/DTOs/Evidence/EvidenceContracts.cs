namespace SOS.BLL.DTOs.Evidence;

public sealed record EvidenceAccessStatusResponse(
    bool IsEnabled,
    bool HasPin,
    DateTime? LockedUntil);

public sealed record CreateEvidencePinRequest(
    Guid UserId,
    string Pin,
    string ConfirmPin);

public sealed record ChangeEvidencePinRequest(
    Guid UserId,
    string CurrentPin,
    string NewPin,
    string ConfirmNewPin);

public sealed record RequestEvidencePinRecoveryRequest(Guid UserId);

public sealed record EvidencePinRecoveryChallengeResponse(int ExpiresInSeconds);

public sealed record VerifyEvidencePinRecoveryRequest(Guid UserId, string Otp);

public sealed record EvidencePinRecoveryVerificationResponse(
    string RecoveryToken,
    DateTime ExpiresAt);

public sealed record ResetEvidencePinRequest(
    Guid UserId,
    string RecoveryToken,
    string NewPin,
    string ConfirmNewPin);

public sealed record SetEvidenceAccessRequest(
    Guid UserId,
    bool IsEnabled,
    string? Pin);

public sealed record VerifyEvidencePinRequest(Guid UserId, string Pin);

public sealed record EvidencePinVerificationResponse(
    bool IsValid,
    DateTime? LockedUntil);

public sealed record EvidenceUploadResponse(
    string FileUrl,
    long FileSizeBytes,
    string MediaType);

public sealed record EvidenceAttachmentRequest(
    string MediaType,
    string FileUrl,
    long FileSizeBytes,
    DateTime? CapturedAt,
    int SortOrder);

public sealed record EvidenceAttachmentResponse(
    Guid EvidenceAttachmentId,
    string MediaType,
    string FileUrl,
    long FileSizeBytes,
    DateTime? CapturedAt,
    int SortOrder,
    DateTime CreatedAt);

public sealed record CreateEvidenceRequest(
    Guid ClientRequestId,
    Guid UserId,
    string Pin,
    Guid? SosRequestId,
    string EvidenceTitle,
    string? Description,
    IReadOnlyList<EvidenceAttachmentRequest> Attachments);

public sealed record UpdateEvidenceRequest(
    Guid ClientRequestId,
    Guid UserId,
    string Pin,
    Guid? SosRequestId,
    string EvidenceTitle,
    string? Description,
    IReadOnlyList<EvidenceAttachmentRequest> Attachments);

public sealed record EvidenceResponse(
    Guid EvidenceId,
    Guid EvidenceGroupId,
    int VersionNumber,
    string VersionStatus,
    Guid? SosRequestId,
    string SourceType,
    string EvidenceTitle,
    string? Description,
    IReadOnlyList<EvidenceAttachmentResponse> Attachments,
    DateTime CreatedAt);

public sealed record EvidenceDetailResponse(
    EvidenceResponse ActiveVersion,
    IReadOnlyList<EvidenceResponse> VersionHistory);
