using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class RescueRepository : GenericRepository<RescueRequest>, IRescueRepository
{
    public RescueRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<(IReadOnlyList<RescueRequest> Items, int TotalCount)> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = Entities.AsNoTracking()
            .Where(rescue => rescue.SupporterUserId == supporterUserId);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(rescue => rescue.SosRequest)
                .ThenInclude(sos => sos.RequesterUser)
            .OrderByDescending(rescue => rescue.AssignedAt)
            .ThenByDescending(rescue => rescue.RescueRequestId)
            .Skip(checked((page - 1) * pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
