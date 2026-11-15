using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class PenaltyRepository : IPenaltyRepository
{
    private readonly SosDbContext _dbContext;

    public PenaltyRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Penalty> Items, int TotalCount)> GetPagedAsync(
        string? search,
        Guid? behaviorId,
        string? audience,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Penalties
            .AsNoTracking()
            .Include(penalty => penalty.Behavior)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(penalty =>
                penalty.PenaltyName.ToLower().Contains(term) ||
                penalty.Behavior.BehaviorCode.ToLower().Contains(term) ||
                penalty.Behavior.BehaviorName.ToLower().Contains(term));
        }

        if (behaviorId.HasValue)
        {
            query = query.Where(penalty => penalty.BehaviorId == behaviorId.Value);
        }

        if (audience == "customer")
        {
            query = query.Where(penalty => penalty.Behavior.TargetActorType == "CUSTOMER");
        }
        else if (audience == "supporter")
        {
            query = query.Where(penalty => penalty.Behavior.TargetActorType == "SUPPORTER");
        }
        else if (audience == "general")
        {
            query = query.Where(penalty => penalty.Behavior.TargetActorType == "GENERAL");
        }

        if (isActive.HasValue)
        {
            query = query.Where(penalty => penalty.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(penalty => penalty.Behavior.BehaviorCode)
            .ThenBy(penalty => penalty.PenaltyName)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<Penalty?> GetByIdAsync(
        Guid penaltyId,
        bool asTracking = false,
        CancellationToken cancellationToken = default)
    {
        var query = asTracking
            ? _dbContext.Penalties.AsQueryable()
            : _dbContext.Penalties.AsNoTracking();
        return query
            .Include(penalty => penalty.Behavior)
            .FirstOrDefaultAsync(penalty => penalty.PenaltyId == penaltyId, cancellationToken);
    }

    public Task<bool> BehaviorExistsAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ViolationBehaviors.AnyAsync(
            behavior => behavior.BehaviorId == behaviorId,
            cancellationToken);
    }

    public Task<ViolationBehavior?> GetBehaviorAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ViolationBehaviors
            .AsNoTracking()
            .FirstOrDefaultAsync(behavior => behavior.BehaviorId == behaviorId, cancellationToken);
    }

    public Task<bool> HasViolationRecordsAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ViolationRecords.AnyAsync(
            record => record.PenaltyId == penaltyId,
            cancellationToken);
    }

    public Task AddAsync(Penalty penalty, CancellationToken cancellationToken = default)
    {
        return _dbContext.Penalties.AddAsync(penalty, cancellationToken).AsTask();
    }

    public async Task<int> SaveWithExclusiveActivationAsync(
        Penalty penalty,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (penalty.IsActive)
            {
                var lockKey = $"penalty-active:{penalty.BehaviorId:N}";
                await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
                    cancellationToken);

                var now = DateTime.UtcNow;
                await _dbContext.Penalties
                    .Where(item => item.BehaviorId == penalty.BehaviorId &&
                                   item.PenaltyId != penalty.PenaltyId &&
                                   item.IsActive)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(item => item.IsActive, false)
                            .SetProperty(item => item.UpdatedAt, now),
                        cancellationToken);
            }

            var affectedRows = await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return affectedRows;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PenaltyDeleteOutcome> DeleteOrDeactivateAsync(
        Guid penaltyId,
        DateTime changedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // The row lock serializes this decision with new foreign-key references.
            var penalty = await _dbContext.Penalties
                .FromSqlInterpolated($"SELECT * FROM penalty WHERE penalty_id = {penaltyId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);
            if (penalty is null)
            {
                await transaction.CommitAsync(cancellationToken);
                return PenaltyDeleteOutcome.NotFound;
            }

            var hasHistory = await _dbContext.ViolationRecords
                .AnyAsync(record => record.PenaltyId == penaltyId, cancellationToken);
            PenaltyDeleteOutcome outcome;
            if (hasHistory)
            {
                penalty.IsActive = false;
                penalty.UpdatedAt = changedAt;
                outcome = PenaltyDeleteOutcome.Deactivated;
            }
            else
            {
                _dbContext.Penalties.Remove(penalty);
                outcome = PenaltyDeleteOutcome.Deleted;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return outcome;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

}
