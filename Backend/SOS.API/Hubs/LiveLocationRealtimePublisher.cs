using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.API.Hubs;

public sealed class LiveLocationRealtimePublisher : ILiveLocationRealtimePublisher
{
    private readonly IHubContext<SafetyAlertHub> _hub;

    public LiveLocationRealtimePublisher(IHubContext<SafetyAlertHub> hub) => _hub = hub;

    public Task PublishLocationAsync(string eventName, IReadOnlyCollection<Guid> recipients,
        LiveLocationResponse location, CancellationToken cancellationToken) =>
        _hub.Clients.Groups(recipients.Select(SafetyAlertHub.UserGroup).ToArray())
            .SendAsync(eventName, location, cancellationToken);

    public Task PublishStoppedAsync(IReadOnlyCollection<Guid> recipients,
        LiveLocationStoppedResponse stopped, CancellationToken cancellationToken) =>
        _hub.Clients.Groups(recipients.Select(SafetyAlertHub.UserGroup).ToArray())
            .SendAsync("LocationSharingStopped", stopped, cancellationToken);

    public Task PublishAccessRevokedAsync(Guid userId, Guid circleId,
        CancellationToken cancellationToken) =>
        _hub.Clients.Group(SafetyAlertHub.UserGroup(userId))
            .SendAsync("LocationAccessRevoked", new { CircleId = circleId }, cancellationToken);
}
