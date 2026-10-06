using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class CheckpointRepository : GenericRepository<Checkpoint>, ICheckpointRepository
{
    public CheckpointRepository(SosDbContext dbContext) : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<Checkpoint>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default)
    {
        var query = Entities
            .AsNoTracking()
            .Include(item => item.CreatedByAppUser)
            .Include(item => item.CreatedByStaff)
            .AsQueryable();
        if (!includeUnapproved)
            query = query.Where(item => item.Status == "approved");

        return await query
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<Checkpoint?> GetDetailAsync(
        Guid checkpointId,
        bool includeUnapproved,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = Entities
            .Include(item => item.CreatedByAppUser)
            .Include(item => item.CreatedByStaff)
            .AsQueryable();
        if (!trackChanges) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(
            item => item.CheckpointId == checkpointId
                && (includeUnapproved || item.Status == "approved"),
            cancellationToken);
    }
}
