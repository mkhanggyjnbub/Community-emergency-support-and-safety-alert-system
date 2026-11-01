using SOS.BLL.DTOs.Map;

namespace SOS.BLL.Services.Interfaces;

public interface IDangerZoneRealtimePublisher
{
    Task PublishChangedAsync(
        DangerZoneResponse zone,
        bool wasPublic,
        CancellationToken cancellationToken = default);

    Task PublishDeletedAsync(
        Guid zoneId,
        bool wasPublic,
        CancellationToken cancellationToken = default);
}
