using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using System.Text.RegularExpressions;

namespace SOS.DAL.Repositories.Implementations;

public sealed class EvidenceRepository : IEvidenceRepository
{
    private readonly SosDbContext _dbContext;
    private readonly IEvidenceFileStorage _fileStorage;
    private readonly ILogger<EvidenceRepository> _logger;
    private static readonly Regex StoredFileName = new(
        "^[a-f0-9]{32}\\.[a-z0-9]{2,8}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public EvidenceRepository(SosDbContext dbContext, IEvidenceFileStorage fileStorage,
        ILogger<EvidenceRepository> logger)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _logger = logger;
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

    public async Task<EvidenceCreateOutcome> TryAddEvidenceAsync(
        Evidence evidence,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        // Serialize creates for one owner across API instances, including requests with different IDs.
        await LockOwnerAsync(evidence.OwnerUserId, cancellationToken);

        var existing = await GetByIdAsync(evidence.OwnerUserId, evidence.EvidenceId, cancellationToken);
        if (existing is not null) return new EvidenceCreateOutcome(existing, null);

        var now = DateTime.UtcNow;
        var dayStart = now.AddHours(-24);
        var recent = await _dbContext.Evidences.AsNoTracking()
            .Where(item => item.OwnerUserId == evidence.OwnerUserId
                && item.VersionNumber == 1
                && item.CreatedAt > dayStart)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => item.CreatedAt)
            .Take(10).ToListAsync(cancellationToken);
        if (RetryAfterSeconds(recent, now) is { } retryAfterSeconds)
            return new EvidenceCreateOutcome(null, retryAfterSeconds);

        evidence.CreatedAt = now;
        await _dbContext.Evidences.AddAsync(evidence, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new EvidenceCreateOutcome(null, null);
    }

    public async Task<Evidence> CreateVersionAsync(
        Guid ownerUserId,
        Guid evidenceGroupId,
        Evidence newVersion,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            cancellationToken);
        await LockOwnerAsync(ownerUserId, cancellationToken);
        var current = await _dbContext.Evidences.SingleOrDefaultAsync(
            evidence =>
                evidence.OwnerUserId == ownerUserId
                && evidence.EvidenceGroupId == evidenceGroupId
                && evidence.VersionStatus == "ACTIVE"
                && evidence.DeletedAt == null,
            cancellationToken) ?? throw new KeyNotFoundException();

        current.VersionStatus = "HIDDEN";
        current.HiddenAt = DateTime.UtcNow;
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
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await LockOwnerAsync(ownerUserId, cancellationToken);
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
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task PurgeExpiredAsync(DateTime cutoff, CancellationToken cancellationToken = default)
    {
        var candidates = await _dbContext.Evidences.AsNoTracking()
            .Where(evidence =>
                (evidence.DeletedAt != null && evidence.DeletedAt <= cutoff)
                || (evidence.DeletedAt == null && evidence.VersionStatus == "HIDDEN"
                    && evidence.HiddenAt != null && evidence.HiddenAt <= cutoff))
            .OrderBy(evidence => evidence.DeletedAt ?? evidence.HiddenAt)
            .Select(evidence => new { evidence.OwnerUserId, evidence.EvidenceId })
            .Take(500).ToListAsync(cancellationToken);

        foreach (var candidate in candidates)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            await LockOwnerAsync(candidate.OwnerUserId, cancellationToken);
            var version = await _dbContext.Evidences.Include(evidence => evidence.Attachments)
                .SingleOrDefaultAsync(evidence => evidence.EvidenceId == candidate.EvidenceId
                    && evidence.OwnerUserId == candidate.OwnerUserId, cancellationToken);
            if (version is null || !IsExpired(version, cutoff)) continue;

            var fileNames = version.Attachments.Select(attachment => GetStoredFileName(attachment.FileUrl))
                .Where(fileName => fileName is not null).Distinct().ToList();
            _dbContext.Evidences.Remove(version);
            await _dbContext.SaveChangesAsync(cancellationToken);
            foreach (var fileName in fileNames)
            {
                if (await EvidenceFileReferencedAsync(candidate.OwnerUserId, fileName!, cancellationToken))
                    continue;
                if (!await _dbContext.EvidenceFileDeletions.AnyAsync(item =>
                        item.OwnerUserId == candidate.OwnerUserId && item.FileName == fileName,
                    cancellationToken))
                    _dbContext.EvidenceFileDeletions.Add(new EvidenceFileDeletion
                    {
                        OwnerUserId = candidate.OwnerUserId,
                        FileName = fileName!,
                        QueuedAt = DateTime.UtcNow
                    });
            }
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        var queuedFiles = await _dbContext.EvidenceFileDeletions.AsNoTracking()
            .OrderBy(item => item.QueuedAt).Take(50)
            .Select(item => new { item.OwnerUserId, item.FileName })
            .ToListAsync(cancellationToken);
        foreach (var queued in queuedFiles)
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            await LockOwnerAsync(queued.OwnerUserId, cancellationToken);
            var item = await _dbContext.EvidenceFileDeletions.SingleOrDefaultAsync(
                entry => entry.OwnerUserId == queued.OwnerUserId && entry.FileName == queued.FileName,
                cancellationToken);
            if (item is null) continue;
            if (await EvidenceFileReferencedAsync(item.OwnerUserId, item.FileName, cancellationToken))
            {
                _dbContext.EvidenceFileDeletions.Remove(item);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                continue;
            }
            try
            {
                await _fileStorage.DeleteAsync(item.OwnerUserId, item.FileName, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception,
                    "Could not delete expired evidence file {FileName} for {OwnerUserId}.",
                    item.FileName, item.OwnerUserId);
                item.QueuedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                continue;
            }
            _dbContext.EvidenceFileDeletions.Remove(item);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private static bool IsExpired(Evidence evidence, DateTime cutoff) =>
        evidence.DeletedAt is { } deletedAt ? deletedAt <= cutoff
        : evidence.VersionStatus == "HIDDEN" && evidence.HiddenAt is { } hiddenAt && hiddenAt <= cutoff;

    private static string? GetStoredFileName(string fileUrl)
    {
        if (!Uri.TryCreate(fileUrl, UriKind.RelativeOrAbsolute, out var uri)) return null;
        var path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString.Split('?')[0];
        if (!path.Contains("/api/evidence/file/", StringComparison.OrdinalIgnoreCase)) return null;
        var fileName = path.Split('/').LastOrDefault();
        return fileName is not null && StoredFileName.IsMatch(fileName) ? fileName : null;
    }

    private Task LockOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
        _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({ownerUserId.ToString()}, 0))",
            cancellationToken);

    internal static int? RetryAfterSeconds(IReadOnlyList<DateTime> newestFirst, DateTime now)
    {
        var retryAfter = 0;
        var lastDay = newestFirst.Where(createdAt => createdAt > now.AddHours(-24)).ToList();
        if (lastDay.Count >= 10)
            retryAfter = SecondsUntil(lastDay[9].AddHours(24), now);

        var lastTenMinutes = lastDay
            .Where(createdAt => createdAt > now.AddMinutes(-10)).ToList();
        if (lastTenMinutes.Count >= 3)
            retryAfter = Math.Max(retryAfter,
                SecondsUntil(lastTenMinutes[2].AddMinutes(10), now));

        return retryAfter > 0 ? retryAfter : null;
    }

    private static int SecondsUntil(DateTime until, DateTime now) =>
        Math.Max(1, (int)Math.Ceiling((until - now).TotalSeconds));

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.SaveChangesAsync(cancellationToken);
}
