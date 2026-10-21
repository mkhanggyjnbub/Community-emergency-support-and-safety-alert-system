using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IEvidenceRepository
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> SosRequestOwnedByUserAsync(
        Guid sosRequestId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> EvidenceFileReferencedAsync(
        Guid ownerUserId,
        string fileName,
        CancellationToken cancellationToken = default);

    Task<EvidencePassword?> GetPasswordAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddPasswordAsync(
        EvidencePassword password,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Evidence>> GetActiveAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Evidence>> GetGroupAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        CancellationToken cancellationToken = default);

    Task<Evidence?> GetByIdAsync(
        Guid ownerUserId,
        Guid evidenceId,
        CancellationToken cancellationToken = default);

    Task<EvidenceCreateOutcome> TryAddEvidenceAsync(
        Evidence evidence,
        CancellationToken cancellationToken = default);

    Task<Evidence> CreateVersionAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        Evidence newVersion,
        CancellationToken cancellationToken = default);

    Task<bool> SoftDeleteGroupAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        DateTime deletedAt,
        CancellationToken cancellationToken = default);

    Task PurgeExpiredAsync(DateTime cutoff, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
