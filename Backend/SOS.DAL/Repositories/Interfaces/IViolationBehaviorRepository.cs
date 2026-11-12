using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IViolationBehaviorRepository
{
    Task<(IReadOnlyList<ViolationBehavior> Items, int TotalCount)> GetPagedAsync(
        string? search,
        string? severity,
        string? audience,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ViolationBehavior?> GetByIdAsync(
        Guid behaviorId,
        bool asTracking = false,
        CancellationToken cancellationToken = default);

    Task<bool> CodeExistsAsync(
        string behaviorCode,
        Guid? excludingBehaviorId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ViolationBehavior behavior,
        CancellationToken cancellationToken = default);

    Task<ViolationBehaviorDeleteOutcome> DeleteOrDeactivateAsync(
        Guid behaviorId,
        DateTime changedAt,
        CancellationToken cancellationToken = default);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
