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

    public async Task<IReadOnlyList<RescueRequest>> GetActiveBySosAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default) =>
        await Entities
            .Where(rescue => rescue.SosRequestId == sosRequestId &&
                (rescue.Status == "pending" || rescue.Status == "accepted" ||
                 rescue.Status == "en_route" || rescue.Status == "arrived"))
            .ToListAsync(cancellationToken);

    public Task<RescueRequest?> GetDetailAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking()
            .Include(rescue => rescue.SosRequest)
                .ThenInclude(sos => sos.RequesterUser)
            .SingleOrDefaultAsync(
                rescue => rescue.RescueRequestId == rescueRequestId &&
                    rescue.SupporterUserId == supporterUserId &&
                    (rescue.Status == "accepted" || rescue.Status == "en_route" ||
                     rescue.Status == "arrived" || rescue.Status == "completed"),
                cancellationToken);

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
