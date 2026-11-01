using SOS.BLL.DTOs.Map;

namespace SOS.BLL.Services.Interfaces;

public interface IDangerousRouteRealtimePublisher
{
    Task PublishChangedAsync(
        DangerousRouteResponse route,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken = default);

    Task PublishDeletedAsync(
        Guid routeId,
        bool wasPublic,
        CancellationToken cancellationToken = default);
}
