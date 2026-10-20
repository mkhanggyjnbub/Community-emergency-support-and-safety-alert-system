using Microsoft.AspNetCore.SignalR;
using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class CheckpointRealtimePublisher : ICheckpointRealtimePublisher
{
    public const string ChangedEvent = "CheckpointChanged";

    private readonly IHubContext<SafetyAlertHub> _hub;
    private readonly ILogger<CheckpointRealtimePublisher> _logger;

    public CheckpointRealtimePublisher(
        IHubContext<SafetyAlertHub> hub,
        ILogger<CheckpointRealtimePublisher> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public async Task PublishChangedAsync(
        CheckpointResponse checkpoint,
        bool wasPublic,
        CancellationToken cancellationToken = default)
    {
        var audience = IsPublic(checkpoint.Status) || wasPublic
            ? SafetyAlertHub.CheckpointViewersGroup
            : SafetyAlertHub.CheckpointManagersGroup;
        var change = new CheckpointRealtimeChange(
            checkpoint.CheckpointId,
            "upserted",
            checkpoint.Status);
        await SendAsync(audience, change, checkpoint.CheckpointId, cancellationToken);
    }

    public async Task PublishDeletedAsync(
        Guid checkpointId,
        bool wasPublic,
        CancellationToken cancellationToken = default)
    {
        var audience = wasPublic
            ? SafetyAlertHub.CheckpointViewersGroup
            : SafetyAlertHub.CheckpointManagersGroup;
        var change = new CheckpointRealtimeChange(checkpointId, "deleted", null);
        await SendAsync(audience, change, checkpointId, cancellationToken);
    }

    private async Task SendAsync(
        string audience,
        CheckpointRealtimeChange change,
        Guid checkpointId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _hub.Clients.Group(audience)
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
                "Could not publish realtime checkpoint change for {CheckpointId}.",
                checkpointId);
        }
    }

    private static bool IsPublic(string status) =>
        string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase);

    private sealed record CheckpointRealtimeChange(
        Guid CheckpointId,
        string ChangeType,
        string? Status);
}
