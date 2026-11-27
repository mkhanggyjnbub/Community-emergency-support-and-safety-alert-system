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
            .Include(u => u.SupporterPerformance)
            .FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);

        if (user is null) return null;

        var recentHistories = await _dbContext.CredibilityHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId)
            .Include(h => h.PointRestoreRequests)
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
            .Include(h => h.PointRestoreRequests)
            .Include(h => h.ViolationRecord)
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
            .Include(history => history.PointRestoreRequests)
            .Include(history => history.ViolationRecord).ThenInclude(record => record!.SourceReport)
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

    public async Task<(System.Collections.Generic.List<PointRestoreRequest> Items, int TotalCount)> GetPagedRestoreRequestsAsync(
        Guid? requesterUserId,
        string? status,
        int pageNumber,
        int pageSize,
        string staffRole,
        CancellationToken cancellationToken = default)
    {
        var query = RestoreRequestQueries.ForStaff(_dbContext, staffRole)
            .Where(request => request.CredibilityHistoryId != null)
            .Include(request => request.RequesterUser)
            .Include(request => request.CredibilityHistory).ThenInclude(history => history!.ViolationRecord)
            .AsQueryable();

        if (requesterUserId.HasValue)
        {
            query = query.Where(request => request.RequesterUserId == requesterUserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(request => request.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.RestoreRequestId)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(List<(Guid UserId, string FullName, string Email, string Role, int RequestCount, int CredibilityCount)> Items, int TotalCount)> GetRestoreAccountsAsync(
        string staffRole, string? status, string? search, int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        var requests = RestoreRequestQueries.ForStaff(_dbContext, staffRole);
        if (!string.IsNullOrWhiteSpace(status))
            requests = requests.Where(request => request.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLowerInvariant();
            requests = requests.Where(request => request.RequesterUser.FullName.ToLower().Contains(term) ||
                request.RequesterUser.Email.ToLower().Contains(term));
        }

        var accounts = requests.GroupBy(request => new
        {
            request.RequesterUserId,
            request.RequesterUser.FullName,
            request.RequesterUser.Email,
            request.RequesterUser.UserType
        }).Select(group => new { group.Key, Count = group.Count(), CredibilityCount = group.Count(request => request.CredibilityHistoryId != null) });
        var totalCount = await accounts.CountAsync(cancellationToken);
        var items = await accounts.OrderByDescending(account => account.Count)
            .ThenBy(account => account.Key.FullName)
            .ThenBy(account => account.Key.RequesterUserId)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items.Select(account => (account.Key.RequesterUserId, account.Key.FullName,
            account.Key.Email, account.Key.UserType, account.Count, account.CredibilityCount)).ToList(), totalCount);
    }

    public Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(
        Guid restoreRequestId,
        string staffRole,
        CancellationToken cancellationToken = default)
    {
        return RestoreRequestQueries.ForStaff(_dbContext, staffRole)
            .Include(request => request.RequesterUser)
            .Include(request => request.CredibilityHistory).ThenInclude(history => history!.ViolationRecord)
            .FirstOrDefaultAsync(
                request => request.RestoreRequestId == restoreRequestId &&
                           request.CredibilityHistoryId != null,
                cancellationToken);
    }

    public async Task<PointRestoreRequest> ReviewRestoreRequestAsync(
        Guid restoreRequestId,
        Guid reviewerStaffId,
        string staffRole,
        string decision,
        int? restoredPoints,
        string reviewNote,
        string historyReason,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var visibleRequests = RestoreRequestQueries.ForStaff(_dbContext, staffRole)
                .Where(item => !item.CredibilityHistory!.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix));
            var request = await visibleRequests
                .Include(item => item.RequesterUser)
                .Include(item => item.CredibilityHistory).ThenInclude(history => history!.ViolationRecord)
                .FirstOrDefaultAsync(
                    item => item.RestoreRequestId == restoreRequestId &&
                            item.CredibilityHistoryId != null,
                    cancellationToken)
                ?? throw new KeyNotFoundException($"Restore request with ID '{restoreRequestId}' was not found.");

            var affectedRows = await _dbContext.PointRestoreRequests
                .Where(item => item.RestoreRequestId == restoreRequestId && item.Status == "pending" &&
                    visibleRequests.Select(visible => visible.RestoreRequestId).Contains(item.RestoreRequestId))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.Status, decision)
                        .SetProperty(item => item.RestoredPoints, restoredPoints)
                        .SetProperty(item => item.ReviewNote, reviewNote)
                        .SetProperty(item => item.ReviewedByStaffId, reviewerStaffId)
                        .SetProperty(item => item.ReviewedAt, reviewedAt),
                    cancellationToken);

            if (affectedRows != 1)
            {
                throw new InvalidOperationException("This restore request has already been reviewed.");
            }

            if (decision == "approved")
            {
                var user = await _dbContext.AppUsers.FirstOrDefaultAsync(
                    item => item.AppUserId == request.RequesterUserId,
                    cancellationToken)
                    ?? throw new KeyNotFoundException("The requester account was not found.");

                var pointDelta = Math.Min(restoredPoints!.Value, Math.Max(0, 100 - user.CredibilityScore));
                user.UpdatedAt = reviewedAt;
                if (pointDelta > 0)
                {
                    user.CredibilityScore += pointDelta;
                    await _dbContext.CredibilityHistories.AddAsync(new CredibilityHistory
                    {
                        HistoryId = Guid.NewGuid(),
                        UserId = user.AppUserId,
                        PointDelta = pointDelta,
                        BalanceAfter = user.CredibilityScore,
                        Reason = historyReason,
                        IdempotencyKey = $"credibility-restore:{restoreRequestId:N}",
                        CreatedAt = reviewedAt
                    }, cancellationToken);
                }
                restoredPoints = pointDelta;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            request.Status = decision;
            request.RestoredPoints = restoredPoints;
            request.ReviewNote = reviewNote;
            request.ReviewedByStaffId = reviewerStaffId;
            request.ReviewedAt = reviewedAt;
            return request;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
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
            var previousScore = user.CredibilityScore;
            user.CredibilityScore = (int)Math.Clamp(
                (long)previousScore + pointDelta,
                0,
                100);
            var appliedDelta = user.CredibilityScore - previousScore;
            if (appliedDelta == 0)
            {
                throw new InvalidOperationException("The update does not change the current credibility score.");
            }
            user.UpdatedAt = DateTime.UtcNow;

            var historyEntry = new CredibilityHistory
            {
                HistoryId = Guid.NewGuid(),
                UserId = targetUserId,
                RuleId = ruleId,
                PointDelta = appliedDelta,
                BalanceAfter = user.CredibilityScore,
                Reason = reason,
                IdempotencyKey = effectiveKey,
                CreatedAt = DateTime.UtcNow
            };

            // Register this as a new row explicitly. Adding an entity with a
            // pre-generated Guid only through the navigation collection can
            // make EF treat it as an existing row and issue an UPDATE, which
            // then raises DbUpdateConcurrencyException because the history ID
            // does not exist yet.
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

    public Task<CredibilityCheckIn?> GetLatestCheckInAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.CredibilityCheckIns
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CheckInDate)
            .ThenByDescending(item => item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(CredibilityCheckIn CheckIn, int CredibilityScore)> CheckInAsync(
        Guid userId,
        DateOnly checkInDate,
        int rewardIntervalDays,
        int baseRewardPoints,
        int maximumStreakBonusPoints,
        int maximumScore,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var user = await _dbContext.AppUsers
                .FirstOrDefaultAsync(item => item.AppUserId == userId, cancellationToken)
                ?? throw new KeyNotFoundException($"User with ID '{userId}' was not found.");

            if (!string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Only an active account can perform a daily check-in.");
            }

            var existing = await _dbContext.CredibilityCheckIns
                .FirstOrDefaultAsync(
                    item => item.UserId == userId && item.CheckInDate == checkInDate,
                    cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return (existing, user.CredibilityScore);
            }

            var previous = await _dbContext.CredibilityCheckIns
                .AsNoTracking()
                .Where(item => item.UserId == userId && item.CheckInDate < checkInDate)
                .OrderByDescending(item => item.CheckInDate)
                .FirstOrDefaultAsync(cancellationToken);
            var streakDays = previous?.CheckInDate == checkInDate.AddDays(-1)
                ? previous.StreakDays + 1
                : 1;
            var completedMilestones = streakDays / rewardIntervalDays;
            var streakBonus = Math.Min(completedMilestones, maximumStreakBonusPoints);
            var requestedReward = streakDays % rewardIntervalDays == 0
                ? baseRewardPoints + streakBonus
                : 0;
            var appliedReward = Math.Min(requestedReward, Math.Max(0, maximumScore - user.CredibilityScore));
            var now = DateTime.UtcNow;
            var checkIn = new CredibilityCheckIn
            {
                CheckInId = Guid.NewGuid(),
                UserId = userId,
                CheckInDate = checkInDate,
                StreakDays = streakDays,
                RewardPoints = appliedReward,
                CreatedAt = now
            };

            await _dbContext.CredibilityCheckIns.AddAsync(checkIn, cancellationToken);
            if (appliedReward > 0)
            {
                user.CredibilityScore += appliedReward;
                user.UpdatedAt = now;
                await _dbContext.CredibilityHistories.AddAsync(new CredibilityHistory
                {
                    HistoryId = Guid.NewGuid(),
                    UserId = userId,
                    PointDelta = appliedReward,
                    BalanceAfter = user.CredibilityScore,
                    Reason = $"Daily check-in reward for a {streakDays}-day streak.",
                    IdempotencyKey = $"credibility-check-in:{userId:N}:{checkInDate:yyyyMMdd}",
                    CreatedAt = now
                }, cancellationToken);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (checkIn, user.CredibilityScore);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

}
