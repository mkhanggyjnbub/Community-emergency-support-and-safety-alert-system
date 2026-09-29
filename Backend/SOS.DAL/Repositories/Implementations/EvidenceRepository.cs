using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class EvidenceRepository : IEvidenceRepository
{
    private readonly SosDbContext _dbContext;

    public EvidenceRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> UserExistsAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _dbContext.AppUsers.AnyAsync(user => user.AppUserId == userId, cancellationToken);

    public Task<bool> SosRequestOwnedByUserAsync(
        Guid sosRequestId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _dbContext.SosRequests.AnyAsync(
            request => request.SosRequestId == sosRequestId
                && request.RequesterUserId == userId,
            cancellationToken);

    public Task<bool> EvidenceFileReferencedAsync(
        Guid ownerUserId,
        string fileName,
        CancellationToken cancellationToken = default) =>
        _dbContext.EvidenceAttachments.AnyAsync(
            attachment => attachment.Evidence.OwnerUserId == ownerUserId
                && (attachment.FileUrl.EndsWith("/" + fileName)
                    || attachment.FileUrl.Contains("/" + fileName + "?")),
            cancellationToken);

    public Task<EvidencePassword?> GetPasswordAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _dbContext.EvidencePasswords.SingleOrDefaultAsync(
            password => password.UserId == userId,
            cancellationToken);

    public async Task AddPasswordAsync(
        EvidencePassword password,
        CancellationToken cancellationToken = default) =>
        await _dbContext.EvidencePasswords.AddAsync(password, cancellationToken);

    public async Task<IReadOnlyList<Evidence>> GetActiveAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default) =>
        await _dbContext.Evidences
            .AsNoTracking()
            .Include(evidence => evidence.Attachments)
            .Where(evidence =>
                evidence.OwnerUserId == ownerUserId
                && evidence.VersionStatus == "ACTIVE"
                && evidence.DeletedAt == null)
            .OrderByDescending(evidence => evidence.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Evidence>> GetGroupAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        CancellationToken cancellationToken = default) =>
        await _dbContext.Evidences
            .AsNoTracking()
            .Include(evidence => evidence.Attachments)
            .Where(evidence =>
                evidence.OwnerUserId == ownerUserId
                && evidence.EvidenceGroupId == evidenceGroupId
                && evidence.DeletedAt == null)
            .OrderByDescending(evidence => evidence.VersionNumber)
            .ToListAsync(cancellationToken);

    public Task<Evidence?> GetByIdAsync(
        Guid ownerUserId,
        Guid evidenceId,
        CancellationToken cancellationToken = default) =>
        _dbContext.Evidences
            .AsNoTracking()
            .Include(evidence => evidence.Attachments)
            .SingleOrDefaultAsync(
                evidence => evidence.OwnerUserId == ownerUserId
                    && evidence.EvidenceId == evidenceId,
                cancellationToken);

    public async Task AddEvidenceAsync(
        Evidence evidence,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.Evidences.AddAsync(evidence, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Evidence> CreateVersionAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        Evidence newVersion,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        var current = await _dbContext.Evidences.SingleOrDefaultAsync(
            evidence =>
                evidence.OwnerUserId == ownerUserId
                && evidence.EvidenceGroupId == evidenceGroupId
                && evidence.VersionStatus == "ACTIVE"
                && evidence.DeletedAt == null,
            cancellationToken) ?? throw new KeyNotFoundException();

        current.VersionStatus = "HIDDEN";
        await _dbContext.SaveChangesAsync(cancellationToken);

        newVersion.VersionNumber = current.VersionNumber + 1;
        await _dbContext.Evidences.AddAsync(newVersion, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return newVersion;
    }

    public async Task<bool> SoftDeleteGroupAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        DateTime deletedAt,
        CancellationToken cancellationToken = default)
    {
        var versions = await _dbContext.Evidences
            .Where(evidence =>
                evidence.OwnerUserId == ownerUserId
                && evidence.EvidenceGroupId == evidenceGroupId
                && evidence.DeletedAt == null)
            .ToListAsync(cancellationToken);
        if (versions.Count == 0)
        {
            return false;
        }

        foreach (var version in versions)
        {
            version.DeletedAt = deletedAt;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.SaveChangesAsync(cancellationToken);
}
