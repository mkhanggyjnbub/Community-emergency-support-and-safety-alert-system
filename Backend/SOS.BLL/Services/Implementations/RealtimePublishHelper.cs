using Microsoft.Extensions.Logging;

namespace SOS.BLL.Services.Implementations;

internal static class RealtimePublishHelper
{
    public static async Task TryPublishAsync(
        Func<Task> publish,
        ILogger? logger,
        string eventName,
        Guid resourceId,
        CancellationToken cancellationToken)
    {
        try
        {
            await publish();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Realtime event {EventName} for resource {ResourceId} could not be published.",
                eventName,
                resourceId);
        }
    }
}
