using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IPenaltyRepository
{
    Task<(IReadOnlyList<Penalty> Items, int TotalCount)> GetPagedAsync(
        string? search,
        Guid? behaviorId,
        string? audience,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<Penalty?> GetByIdAsync(
        Guid penaltyId,
        bool asTracking = false,
        CancellationToken cancellationToken = default);

    Task<bool> BehaviorExistsAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default);

    Task<ViolationBehavior?> GetBehaviorAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default);

    Task<bool> HasViolationRecordsAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Penalty penalty, CancellationToken cancellationToken = default);

    Task<int> SaveWithExclusiveActivationAsync(
        Penalty penalty,
        CancellationToken cancellationToken = default);

    Task<PenaltyDeleteOutcome> DeleteOrDeactivateAsync(
        Guid penaltyId,
        DateTime changedAt,
        CancellationToken cancellationToken = default);

}
