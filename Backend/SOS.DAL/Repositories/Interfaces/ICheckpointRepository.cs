using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface ICheckpointRepository
{
    Task<IReadOnlyList<CheckpointData>> GetVisibleAsync(
        bool includeUnapproved,
        CancellationToken cancellationToken = default);

    Task<CheckpointData?> GetDetailAsync(
        Guid checkpointId,
        bool includeUnapproved,
        CancellationToken cancellationToken = default);

    Task<CheckpointData?> GetByClientRequestIdAsync(
        Guid clientRequestId,
        CancellationToken cancellationToken = default);

    Task<CheckpointData> CreateAsync(
        CreateCheckpointData checkpoint,
        CancellationToken cancellationToken = default);

    Task<CheckpointUpdateResult?> UpdateAsync(
        UpdateCheckpointData checkpoint,
        CancellationToken cancellationToken = default);

    Task<CheckpointDeleteResult?> DeleteAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default);
}
