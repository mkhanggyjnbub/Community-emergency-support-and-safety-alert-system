using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class ViolationBehaviorRepository : IViolationBehaviorRepository
{
    private readonly SosDbContext _dbContext;

    public ViolationBehaviorRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<ViolationBehavior> Items, int TotalCount)> GetPagedAsync(
        string? search,
        string? severity,
        string? audience,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.ViolationBehaviors.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(behavior =>
                behavior.BehaviorCode.ToLower().Contains(term) ||
                behavior.BehaviorName.ToLower().Contains(term) ||
                behavior.Description.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(severity))
        {
            query = query.Where(behavior => behavior.Severity == severity);
        }

        if (audience == "customer")
        {
            query = query.Where(behavior =>
                behavior.BehaviorCode.StartsWith("CUSTOMER_"));
        }
        else if (audience == "supporter")
        {
            query = query.Where(behavior =>
                behavior.BehaviorCode.StartsWith("SUPPORTER_"));
        }
        else if (audience == "general")
        {
            query = query.Where(behavior =>
                behavior.BehaviorCode.StartsWith("GENERAL_"));
        }

        if (isActive.HasValue)
        {
            query = query.Where(behavior => behavior.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(behavior => behavior.BehaviorCode)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<ViolationBehavior?> GetByIdAsync(
        Guid behaviorId,
        bool asTracking = false,
        CancellationToken cancellationToken = default)
    {
        var query = asTracking
            ? _dbContext.ViolationBehaviors.AsQueryable()
            : _dbContext.ViolationBehaviors.AsNoTracking();
        return query.FirstOrDefaultAsync(
            behavior => behavior.BehaviorId == behaviorId,
            cancellationToken);
    }

    public Task<bool> CodeExistsAsync(
        string behaviorCode,
        Guid? excludingBehaviorId = null,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ViolationBehaviors.AnyAsync(
            behavior => behavior.BehaviorCode == behaviorCode &&
                        (!excludingBehaviorId.HasValue || behavior.BehaviorId != excludingBehaviorId.Value),
            cancellationToken);
    }

    public async Task<bool> HasDependenciesAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Penalties.AnyAsync(
                   penalty => penalty.BehaviorId == behaviorId,
                   cancellationToken) ||
               await _dbContext.ViolationRecords.AnyAsync(
                   record => record.BehaviorId == behaviorId,
                   cancellationToken) ||
               await _dbContext.SystemActivityLogs.AnyAsync(log => log.ActionCode == "REPORT_CREATED"
                   && log.EntityType == "report" && log.Metadata != null
                   && EF.Functions.JsonContains(log.Metadata, "{\"behaviorId\":\"" + behaviorId.ToString() + "\"}")
                   && _dbContext.Reports.Any(report => report.ReportId == log.EntityId), cancellationToken);
    }

    public Task AddAsync(
        ViolationBehavior behavior,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ViolationBehaviors.AddAsync(behavior, cancellationToken).AsTask();
    }

    public void Delete(ViolationBehavior behavior)
    {
        _dbContext.ViolationBehaviors.Remove(behavior);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }
}
