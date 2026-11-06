using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IRescueRepository : IGenericRepository<RescueRequest>
{
    Task<IReadOnlyList<RescueRequest>> GetActiveBySosAsync(
        Guid sosRequestId,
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
}
