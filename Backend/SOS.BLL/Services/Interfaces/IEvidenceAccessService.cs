using SOS.BLL.DTOs.EvidenceAccess;

namespace SOS.BLL.Services.Interfaces;

public interface IEvidenceAccessService
{
    Task<EvidenceAccessMetadataResponse> GetSendEvidenceAccessMetadataAsync(Guid adminId, Guid userId, Guid? sosId, CancellationToken ct = default);
    Task<EvidenceAccessRequestResponse> SendEvidenceAccessAsync(Guid adminId, SendEvidenceAccessRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessRequestResponse>> ViewEvidenceAccessesAsync(Guid adminId, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessRequestResponse>> GetEvidenceAccessReviewsAsync(Guid userId, CancellationToken ct = default);
    Task<EvidenceAccessRequestResponse> GetEvidenceAccessReviewAsync(Guid userId, Guid requestId, CancellationToken ct = default);
    Task<EvidenceAccessOtpResponse> IssueEvidenceAccessReviewOtpAsync(Guid userId, Guid requestId, CancellationToken ct = default);
    Task<EvidenceAccessGrantResponse> ApproveEvidenceAccessReviewAsync(Guid userId, Guid requestId, ApproveEvidenceAccessRequest request, CancellationToken ct = default);
    Task RejectEvidenceAccessReviewAsync(Guid userId, Guid requestId, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessGrantResponse>> GetReviewedEvidenceAccessGrantsAsync(Guid userId, CancellationToken ct = default);
    Task RevokeEvidenceAccessReviewAsync(Guid userId, Guid grantId, CancellationToken ct = default);
    Task<GrantedEvidenceResponse> ViewEvidenceAccessAsync(Guid adminId, Guid grantId, Guid evidenceId, CancellationToken ct = default);
    Task<GrantedEvidenceExportManifestResponse> GetEvidenceAccessExportManifestAsync(Guid adminId, Guid grantId, Guid evidenceId, CancellationToken ct = default);
    Task<EvidenceAccessFile> ExportEvidenceAccessAsync(Guid adminId, Guid grantId, CancellationToken ct = default);
    Task<EvidenceAccessFile> DownloadEvidenceAccessAttachmentAsync(Guid adminId, Guid grantId, Guid evidenceId, Guid attachmentId, bool export, CancellationToken ct = default);
}
