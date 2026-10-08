using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ICheckpointRepository : IGenericRepository<Checkpoint>
{
    Task<IReadOnlyList<Checkpoint>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default);

    Task<Checkpoint?> GetDetailAsync(
        Guid checkpointId,
        bool includeUnapproved,
        bool trackChanges,
        CancellationToken cancellationToken = default);
}
