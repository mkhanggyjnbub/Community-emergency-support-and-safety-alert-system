namespace SOS.BLL.DTOs.EvidenceAccess;

public sealed record CreateEvidenceAccessRequest(
    Guid TargetUserId,
    Guid? TargetSosRequestId,
    string Reason,
    bool AllEvidenceForSos,
    IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<string> Permissions);

public sealed record EvidenceAccessMetadataResponse(
    Guid TargetUserId,
    Guid? SosRequestId,
    IReadOnlyList<EvidenceAccessMetadataItem> Evidence);

public sealed record EvidenceAccessMetadataItem(Guid EvidenceId, Guid? SosRequestId, DateTime CreatedAt, int AttachmentCount);

public sealed record EvidenceAccessRequestResponse(
    Guid RequestId,
    Guid RequestedByAdminId,
    string AdminName,
    Guid TargetUserId,
    Guid? TargetSosRequestId,
    string Reason,
    string ScopeType,
    IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<string> Permissions,
    string Status,
    DateTime CreatedAt,
    DateTime RequestExpiresAt,
    DateTime? ApprovedAt,
    DateTime? RejectedAt,
    EvidenceAccessGrantResponse? Grant);

public sealed record EvidenceAccessGrantResponse(
    Guid GrantId,
    Guid RequestId,
    Guid AdminId,
    string AdminName,
    Guid TargetUserId,
    IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<string> Permissions,
    DateTime GrantedAt,
    DateTime ExpiresAt,
    DateTime? RevokedAt,
    string Status);

public sealed record EvidenceAccessOtpResponse(string Otp, DateTime ExpiresAt, int RetryAfterSeconds);
public sealed record ApproveEvidenceAccessRequest(string Otp);

public sealed record GrantedEvidenceResponse(
    Guid EvidenceId,
    Guid? SosRequestId,
    string Title,
    string? Description,
    DateTime CreatedAt,
    IReadOnlyList<GrantedEvidenceAttachmentResponse> Attachments);

public sealed record GrantedEvidenceAttachmentResponse(
    Guid AttachmentId, string MediaType, long FileSizeBytes, DateTime? CapturedAt, int SortOrder);

public sealed record GrantedEvidenceExportManifestResponse(
    Guid EvidenceId, IReadOnlyList<GrantedEvidenceAttachmentResponse> Attachments);

public sealed record EvidenceAccessFile(byte[] Bytes, string ContentType, string FileName);
