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

    Task<IReadOnlyList<CheckpointData>> GetOwnedByUserAsync(
        Guid userId,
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

    Task<CheckpointChangeRequestData?> GetPendingChangeRequestAsync(
        Guid checkpointId,
        CancellationToken cancellationToken = default);

    Task<CheckpointChangeRequestData?> GetChangeRequestAsync(
        Guid changeRequestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CheckpointChangeRequestData>> GetPendingChangeRequestsAsync(
        CancellationToken cancellationToken = default);

    Task<CheckpointChangeRequestData> CreateChangeRequestAsync(
        CreateCheckpointChangeRequestData request,
        CancellationToken cancellationToken = default);

    Task<CheckpointChangeReviewResult?> ReviewChangeRequestAsync(
        Guid changeRequestId,
        Guid reviewerStaffId,
        bool approved,
        string? reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default);
}
