using SOS.BLL.DTOs.EvidenceAccess;

namespace SOS.BLL.Services.Interfaces;

public interface IEvidenceAccessService
{
    Task<EvidenceAccessMetadataResponse> GetMetadataAsync(Guid adminId, Guid userId, Guid? sosId, CancellationToken ct = default);
    Task<EvidenceAccessRequestResponse> CreateRequestAsync(Guid adminId, CreateEvidenceAccessRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessRequestResponse>> GetAdminRequestsAsync(Guid adminId, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessRequestResponse>> GetUserRequestsAsync(Guid userId, CancellationToken ct = default);
    Task<EvidenceAccessRequestResponse> GetRequestAsync(Guid actorId, bool isStaff, Guid requestId, CancellationToken ct = default);
    Task<EvidenceAccessOtpResponse> SendApprovalOtpAsync(Guid userId, Guid requestId, CancellationToken ct = default);
    Task<EvidenceAccessGrantResponse> ApproveAsync(Guid userId, Guid requestId, ApproveEvidenceAccessRequest request, CancellationToken ct = default);
    Task RejectAsync(Guid userId, Guid requestId, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessGrantResponse>> GetUserGrantsAsync(Guid userId, CancellationToken ct = default);
    Task RevokeAsync(Guid userId, Guid grantId, CancellationToken ct = default);
    Task<GrantedEvidenceResponse> GetGrantedEvidenceAsync(Guid adminId, Guid grantId, Guid evidenceId, CancellationToken ct = default);
    Task<GrantedEvidenceExportManifestResponse> GetExportManifestAsync(Guid adminId, Guid grantId, Guid evidenceId, CancellationToken ct = default);
    Task<EvidenceAccessFile> DownloadGrantedAttachmentAsync(Guid adminId, Guid grantId, Guid evidenceId, Guid attachmentId, bool export, CancellationToken ct = default);
}
