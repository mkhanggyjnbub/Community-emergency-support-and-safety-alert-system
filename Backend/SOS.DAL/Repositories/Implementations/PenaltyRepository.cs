using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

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
            query = query.Where(penalty =>
                penalty.Behavior.BehaviorCode.StartsWith("CUSTOMER_") ||
                penalty.Behavior.BehaviorCode.StartsWith("GENERAL_"));
        }
        else if (audience == "supporter")
        {
            query = query.Where(penalty =>
                penalty.Behavior.BehaviorCode.StartsWith("SUPPORTER_") ||
                penalty.Behavior.BehaviorCode.StartsWith("GENERAL_"));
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

    public Task<bool> HasActivePenaltyForBehaviorAsync(
        Guid behaviorId,
        Guid? excludingPenaltyId = null,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Penalties.AnyAsync(
            penalty => penalty.BehaviorId == behaviorId &&
                       penalty.IsActive &&
                       (!excludingPenaltyId.HasValue || penalty.PenaltyId != excludingPenaltyId.Value),
            cancellationToken);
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

    public void Delete(Penalty penalty)
    {
        _dbContext.Penalties.Remove(penalty);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }
}
