using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IRescueRepository : IGenericRepository<RescueRequest>
{
    Task<(IReadOnlyList<RescueRequest> Items, int TotalCount)> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
