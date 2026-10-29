using SOS.DAL.Entities;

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

    Task<bool> HasDependenciesAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ViolationBehavior behavior,
        CancellationToken cancellationToken = default);

    void Delete(ViolationBehavior behavior);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
