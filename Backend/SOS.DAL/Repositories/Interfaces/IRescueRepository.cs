using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IRescueRepository : IGenericRepository<RescueRequest>
{
    Task<IReadOnlyList<RescueRequest>> GetActiveBySosAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<Guid>> GetBusySupporterIdsAsync(
        IReadOnlyCollection<Guid> supporterUserIds,
        CancellationToken cancellationToken = default);

    Task<RescueRequest?> GetArrivalCandidateAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default);

    Task<RescueRequest?> GetDetailAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<RescueRequest> Items, int TotalCount)> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<RescueRequest> Items, int TotalCount)> GetPendingReviewAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<RescueRequest?> GetReviewDetailAsync(
        Guid rescueRequestId,
        CancellationToken cancellationToken = default);

    Task<RescueRewardPolicyData?> GetRewardPolicyDataAsync(
        Guid rescueRequestId,
        DateTime pairWindowStart,
        DateTime historyWindowStart,
        DateTime dayStart,
        DateTime dayEnd,
        CancellationToken cancellationToken = default);

    Task<RescueReviewPersistenceResult?> ReviewCompletionAsync(
        Guid rescueRequestId,
        Guid dispatcherStaffId,
        bool approved,
        string? reviewNote,
        int rewardPoints,
        int dailyPointCap,
        DateTime pairWindowStart,
        DateTime dayStart,
        DateTime dayEnd,
        bool overridePairLimit,
        string? overrideReason,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default);
}
