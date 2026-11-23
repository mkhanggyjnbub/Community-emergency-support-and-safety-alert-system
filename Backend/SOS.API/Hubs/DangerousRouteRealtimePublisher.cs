using Microsoft.AspNetCore.SignalR;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class DangerousRouteRealtimePublisher : IDangerousRouteRealtimePublisher
{
    public const string ChangedEvent = "DangerousRouteChanged";

    private readonly IHubContext<SafetyAlertHub> _hub;
    private readonly ILogger<DangerousRouteRealtimePublisher> _logger;

    public DangerousRouteRealtimePublisher(
        IHubContext<SafetyAlertHub> hub,
        ILogger<DangerousRouteRealtimePublisher> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task PublishChangedAsync(
        DangerousRouteResponse route,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken = default)
    {
        var isPublic = IsPublic(route.Status, route.Visibility, route.ExpiresAt);
        var audience = isPublic || wasPublic
            ? SafetyAlertHub.MapViewersGroup
            : SafetyAlertHub.MapManagersGroup;
        var audiences = isPublic || wasPublic || ownerUserId is null
            ? [audience]
            : new[] { audience, SafetyAlertHub.UserGroup(ownerUserId.Value) };
        return SendAsync(
            audiences,
            new DangerousRouteRealtimeChange(route.RouteId, "upserted", route.Status),
            route.RouteId,
            cancellationToken);
    }

    public Task PublishDeletedAsync(
        Guid routeId,
        bool wasPublic,
        CancellationToken cancellationToken = default) =>
        SendAsync(
            [wasPublic ? SafetyAlertHub.MapViewersGroup : SafetyAlertHub.MapManagersGroup],
            new DangerousRouteRealtimeChange(routeId, "deleted", null),
            routeId,
            cancellationToken);

    private async Task SendAsync(
        IReadOnlyList<string> audiences,
        DangerousRouteRealtimeChange change,
        Guid routeId,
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
                "Could not publish realtime dangerous route change for {RouteId}.",
                routeId);
        }
    }

    private static bool IsPublic(string status, string visibility, DateTime? expiresAt) =>
        string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase)
        && string.Equals(visibility, "public", StringComparison.OrdinalIgnoreCase)
        && (expiresAt is null || expiresAt > DateTime.UtcNow);

    private sealed record DangerousRouteRealtimeChange(
        Guid RouteId,
        string ChangeType,
        string? Status);
}
