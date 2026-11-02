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
        Guid? ownerUserId,
        CancellationToken cancellationToken = default)
    {
        var isPublic = IsPublic(checkpoint.Status, checkpoint.Visibility, checkpoint.ExpiresAt);
        var audience = isPublic || wasPublic
            ? SafetyAlertHub.CheckpointViewersGroup
            : SafetyAlertHub.CheckpointManagersGroup;
        var audiences = isPublic || wasPublic || ownerUserId is null
            ? [audience]
            : new[] { audience, SafetyAlertHub.UserGroup(ownerUserId.Value) };
        var change = new CheckpointRealtimeChange(
            checkpoint.CheckpointId,
            "upserted",
            checkpoint.Status);
        await SendAsync(audiences, change, checkpoint.CheckpointId, cancellationToken);
    }

    public async Task PublishDeletedAsync(
        Guid checkpointId,
        bool wasPublic,
        Guid? ownerUserId,
        CancellationToken cancellationToken = default)
    {
        var audience = wasPublic
            ? SafetyAlertHub.CheckpointViewersGroup
            : SafetyAlertHub.CheckpointManagersGroup;
        var audiences = wasPublic || ownerUserId is null
            ? [audience]
            : new[] { audience, SafetyAlertHub.UserGroup(ownerUserId.Value) };
        var change = new CheckpointRealtimeChange(checkpointId, "deleted", null);
        await SendAsync(audiences, change, checkpointId, cancellationToken);
    }

    private async Task SendAsync(
        IReadOnlyList<string> audiences,
        CheckpointRealtimeChange change,
        Guid checkpointId,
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
                "Could not publish realtime checkpoint change for {CheckpointId}.",
                checkpointId);
        }
    }

    private static bool IsPublic(string status, string visibility, DateTime? expiresAt) =>
        string.Equals(status, "approved", StringComparison.OrdinalIgnoreCase)
        && string.Equals(visibility, "public", StringComparison.OrdinalIgnoreCase)
        && (expiresAt is null || expiresAt > DateTime.UtcNow);

    private sealed record CheckpointRealtimeChange(
        Guid CheckpointId,
        string ChangeType,
        string? Status);
}
