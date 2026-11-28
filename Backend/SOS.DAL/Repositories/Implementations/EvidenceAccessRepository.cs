using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class EvidenceAccessRepository(SosDbContext db) : IEvidenceAccessRepository
{
    private IQueryable<EvidenceAccessRequest> Requests => db.EvidenceAccessRequests
        .Include(x => x.Items).Include(x => x.Grant);

    public Task<EvidenceAccessRequest?> GetRequestAsync(Guid requestId, CancellationToken cancellationToken = default) =>
        Requests.SingleOrDefaultAsync(x => x.EvidenceAccessRequestId == requestId, cancellationToken);

    public async Task<IReadOnlyList<EvidenceAccessRequest>> GetRequestsForStaffAsync(Guid staffId, CancellationToken cancellationToken = default) =>
        await Requests.AsNoTracking().Where(x => x.RequestedByStaffId == staffId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<EvidenceAccessRequest>> GetRequestsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await Requests.AsNoTracking().Where(x => x.TargetUserId == userId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<EvidenceAccessRequest>> GetPendingCandidatesAsync(Guid staffId, Guid userId, Guid? sosId,
        CancellationToken cancellationToken = default) => await Requests
        .Where(x => x.RequestedByStaffId == staffId && x.TargetUserId == userId
            && x.TargetSosRequestId == sosId && x.Status == "pending")
        .ToListAsync(cancellationToken);

    public Task<int> CountRecentRequestsAsync(Guid staffId, Guid userId, DateTime since, CancellationToken cancellationToken = default) =>
        db.EvidenceAccessRequests.CountAsync(x => x.RequestedByStaffId == staffId
            && x.TargetUserId == userId && x.CreatedAt >= since, cancellationToken);

    public async Task<IReadOnlyList<Evidence>> GetScopeEvidenceAsync(Guid userId, Guid? sosId,
        IReadOnlyCollection<Guid> evidenceIds, bool allForSos, CancellationToken cancellationToken = default)
    {
        var query = db.Evidences.AsNoTracking().Include(x => x.Attachments)
            .Where(x => x.OwnerUserId == userId && x.VersionStatus == "ACTIVE" && x.DeletedAt == null);
        query = allForSos
            ? query.Where(x => sosId != null && x.SosRequestId == sosId)
            : query.Where(x => evidenceIds.Contains(x.EvidenceId));
        return await query.OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken);
    }

    public Task<Evidence?> GetEvidenceAsync(Guid userId, Guid evidenceId, CancellationToken cancellationToken = default) =>
        db.Evidences.AsNoTracking().Include(x => x.Attachments).SingleOrDefaultAsync(x =>
            x.OwnerUserId == userId && x.EvidenceId == evidenceId && x.VersionStatus == "ACTIVE"
            && x.DeletedAt == null, cancellationToken);

    public Task<EvidenceAttachment?> GetAttachmentAsync(Guid evidenceId, Guid attachmentId, CancellationToken cancellationToken = default) =>
        db.EvidenceAttachments.AsNoTracking().SingleOrDefaultAsync(x =>
            x.EvidenceId == evidenceId && x.EvidenceAttachmentId == attachmentId, cancellationToken);

    public Task<EvidenceAccessGrant?> GetGrantAsync(Guid grantId, CancellationToken cancellationToken = default) =>
        db.EvidenceAccessGrants.Include(x => x.Request).ThenInclude(x => x.Items)
            .SingleOrDefaultAsync(x => x.EvidenceAccessGrantId == grantId, cancellationToken);

    public async Task<IReadOnlyList<EvidenceAccessGrant>> GetGrantsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.EvidenceAccessGrants.AsNoTracking().Include(x => x.Request).ThenInclude(x => x.Items)
            .Where(x => x.TargetUserId == userId).OrderByDescending(x => x.GrantedAt).ToListAsync(cancellationToken);

    public Task AddRequestAsync(EvidenceAccessRequest request, CancellationToken cancellationToken = default) =>
        db.EvidenceAccessRequests.AddAsync(request, cancellationToken).AsTask();

    public Task AddGrantAsync(EvidenceAccessGrant grant, CancellationToken cancellationToken = default) =>
        db.EvidenceAccessGrants.AddAsync(grant, cancellationToken).AsTask();

    public Task AddAuditAsync(EvidenceAccessAuditLog audit, CancellationToken cancellationToken = default) =>
        db.EvidenceAccessAuditLogs.AddAsync(audit, cancellationToken).AsTask();

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await db.SaveChangesAsync(cancellationToken);
}
