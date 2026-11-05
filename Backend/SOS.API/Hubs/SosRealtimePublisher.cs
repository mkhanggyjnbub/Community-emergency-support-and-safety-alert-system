using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class SosRealtimePublisher(
    IHubContext<SafetyAlertHub> hub,
    ILogger<SosRealtimePublisher> logger) : ISosRealtimePublisher
{
    public const string SosUpdatedEvent = "SosUpdated";
    public const string RescueStatusChangedEvent = "RescueStatusChanged";

    public Task PublishSosUpdatedAsync(
        Guid sosRequestId,
        string status,
        CancellationToken cancellationToken = default) => SendAsync(
            SosUpdatedEvent,
            new SosRealtimeChange(sosRequestId, status),
            sosRequestId,
            cancellationToken);

    public Task PublishRescueStatusChangedAsync(
        Guid sosRequestId,
        Guid rescueRequestId,
        string status,
        CancellationToken cancellationToken = default) => SendAsync(
            RescueStatusChangedEvent,
            new RescueRealtimeChange(sosRequestId, rescueRequestId, status),
            sosRequestId,
            cancellationToken);

    private async Task SendAsync<T>(
        string eventName,
        T change,
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients.Group(SafetyAlertHub.MapViewersGroup)
                .SendAsync(eventName, change, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Could not publish realtime SOS change for {SosRequestId}.",
                sosRequestId);
        }
    }

    private sealed record SosRealtimeChange(Guid SosRequestId, string Status);

    private sealed record RescueRealtimeChange(
        Guid SosRequestId,
        Guid RescueRequestId,
        string Status);
}
