using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class CredibilityRepository : ICredibilityRepository
{
    private readonly SosDbContext _dbContext;

    public CredibilityRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AppUser?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);
    }

    public async Task<AppUser?> GetUserCredibilityWithHistoryAsync(
        Guid userId, 
        int maxHistoryCount = 10, 
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);

        if (user is null) return null;

        var recentHistories = await _dbContext.CredibilityHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.CreatedAt)
            .Take(maxHistoryCount)
            .ToListAsync(cancellationToken);

        user.CredibilityHistories = recentHistories;
        return user;
    }

    public async Task<(System.Collections.Generic.List<CredibilityHistory> Items, int TotalCount)> GetPagedCredibilityHistoryAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        DateTime? fromDate,
        DateTime? toDate,
        string? searchReason,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.CredibilityHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId);

        if (fromDate.HasValue)
        {
            query = query.Where(h => h.CreatedAt >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(h => h.CreatedAt <= toDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchReason))
        {
            query = query.Where(h => h.Reason.Contains(searchReason));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(h => h.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<CredibilityHistory?> GetCredibilityHistoryByIdAsync(
        Guid historyId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.CredibilityHistories
            .AsNoTracking()
            .FirstOrDefaultAsync(history => history.HistoryId == historyId, cancellationToken);
    }

    public Task<bool> HasPendingRestoreRequestAsync(
        Guid requesterUserId,
        Guid credibilityHistoryId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PointRestoreRequests
            .AsNoTracking()
            .AnyAsync(
                request => request.RequesterUserId == requesterUserId &&
                           request.CredibilityHistoryId == credibilityHistoryId &&
                           request.Status == "pending",
                cancellationToken);
    }

    public async Task<PointRestoreRequest> AddRestoreRequestAsync(
        PointRestoreRequest request,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.PointRestoreRequests.AddAsync(request, cancellationToken);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return request;
        }
        catch (DbUpdateException)
        {
            _dbContext.Entry(request).State = EntityState.Detached;
            if (request.CredibilityHistoryId.HasValue &&
                await HasPendingRestoreRequestAsync(
                    request.RequesterUserId,
                    request.CredibilityHistoryId.Value,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "A restore request for this credibility deduction is already pending.");
            }

            throw;
        }
    }

    public async Task<AppUser> UpdateUserCredibilityPointAsync(
        Guid targetUserId,
        int pointDelta,
        string reason,
        Guid? ruleId = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.AppUsers
            .FirstOrDefaultAsync(u => u.AppUserId == targetUserId, cancellationToken);

        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{targetUserId}' was not found.");
        }

        var effectiveKey = string.IsNullOrWhiteSpace(idempotencyKey) ? Guid.NewGuid().ToString() : idempotencyKey;

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var exists = await _dbContext.CredibilityHistories
                .AnyAsync(h => h.IdempotencyKey == idempotencyKey, cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException($"Duplicate request: IdempotencyKey '{idempotencyKey}' has already been processed.");
            }
        }

        using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            user.CredibilityScore = Math.Max(0, user.CredibilityScore + pointDelta);
            user.UpdatedAt = DateTime.UtcNow;

            var historyEntry = new CredibilityHistory
            {
                HistoryId = Guid.NewGuid(),
                UserId = targetUserId,
                RuleId = ruleId,
                PointDelta = pointDelta,
                BalanceAfter = user.CredibilityScore,
                Reason = reason,
                IdempotencyKey = effectiveKey,
                CreatedAt = DateTime.UtcNow
            };

            await _dbContext.CredibilityHistories.AddAsync(historyEntry, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return user;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
