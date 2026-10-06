using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.BLL.Services.Interfaces;

public interface ILiveLocationRealtimePublisher
{
    Task PublishLocationAsync(string eventName, IReadOnlyCollection<Guid> recipients,
        LiveLocationResponse location, CancellationToken cancellationToken);
    Task PublishStoppedAsync(IReadOnlyCollection<Guid> recipients,
        LiveLocationStoppedResponse stopped, CancellationToken cancellationToken);
    Task PublishAccessRevokedAsync(Guid userId, Guid circleId, CancellationToken cancellationToken);
}
