using SOS.BLL.DTOs.Map;

namespace SOS.BLL.Services.Interfaces;

public interface ICheckpointRealtimePublisher
{
    Task PublishChangedAsync(
        CheckpointResponse checkpoint,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken = default);

    Task PublishDeletedAsync(
        Guid checkpointId,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken = default);
}
