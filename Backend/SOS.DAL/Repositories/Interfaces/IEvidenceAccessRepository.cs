using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IEvidenceAccessRepository
{
    Task<EvidenceAccessRequest?> GetRequestAsync(Guid requestId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvidenceAccessRequest>> GetRequestsForStaffAsync(Guid staffId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvidenceAccessRequest>> GetRequestsForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvidenceAccessRequest>> GetPendingCandidatesAsync(Guid staffId, Guid userId, Guid? sosId,
        CancellationToken cancellationToken = default);
    Task<int> CountRecentRequestsAsync(Guid staffId, Guid userId, DateTime since, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Evidence>> GetScopeEvidenceAsync(Guid userId, Guid? sosId, IReadOnlyCollection<Guid> evidenceIds,
        bool allForSos, CancellationToken cancellationToken = default);
    Task<Evidence?> GetEvidenceAsync(Guid userId, Guid evidenceId, CancellationToken cancellationToken = default);
    Task<EvidenceAttachment?> GetAttachmentAsync(Guid evidenceId, Guid attachmentId, CancellationToken cancellationToken = default);
    Task<EvidenceAccessGrant?> GetGrantAsync(Guid grantId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EvidenceAccessGrant>> GetGrantsForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddRequestAsync(EvidenceAccessRequest request, CancellationToken cancellationToken = default);
    Task AddGrantAsync(EvidenceAccessGrant grant, CancellationToken cancellationToken = default);
    Task AddAuditAsync(EvidenceAccessAuditLog audit, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
