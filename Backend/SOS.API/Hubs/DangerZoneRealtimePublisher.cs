using Microsoft.AspNetCore.SignalR;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class DangerZoneRealtimePublisher : IDangerZoneRealtimePublisher
{
    public const string ChangedEvent = "DangerZoneChanged";

    private readonly IHubContext<SafetyAlertHub> _hub;
    private readonly ILogger<DangerZoneRealtimePublisher> _logger;

    public DangerZoneRealtimePublisher(
        IHubContext<SafetyAlertHub> hub,
        ILogger<DangerZoneRealtimePublisher> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task PublishChangedAsync(
        DangerZoneResponse zone,
        bool wasPublic,
        CancellationToken cancellationToken = default) =>
        SendAsync(
            [IsPublic(zone.Status) || wasPublic
                ? SafetyAlertHub.MapViewersGroup
                : SafetyAlertHub.MapManagersGroup],
            new DangerZoneRealtimeChange(zone.ZoneId, "upserted", zone.Status),
            zone.ZoneId,
            cancellationToken);

    public Task PublishDeletedAsync(
        Guid zoneId,
        bool wasPublic,
        CancellationToken cancellationToken = default) =>
        SendAsync(
            [wasPublic ? SafetyAlertHub.MapViewersGroup : SafetyAlertHub.MapManagersGroup],
            new DangerZoneRealtimeChange(zoneId, "deleted", null),
            zoneId,
            cancellationToken);

    private async Task SendAsync(
        IReadOnlyList<string> audiences,
        DangerZoneRealtimeChange change,
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hub.Clients.Groups(audiences)
                .SendAsync(ChangedEvent, change, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Could not publish realtime danger zone change for {ZoneId}.",
                zoneId);
        }
    }

    private static bool IsPublic(string status) =>
        string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase);

    private sealed record DangerZoneRealtimeChange(
        Guid ZoneId,
        string ChangeType,
        string? Status);
}
