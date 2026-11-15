namespace SOS.BLL.Services.Interfaces;

public interface ISosRealtimePublisher
{
    Task PublishSosUpdatedAsync(
        Guid sosRequestId,
        string status,
        CancellationToken cancellationToken = default);

    Task PublishRescueStatusChangedAsync(
        Guid sosRequestId,
        Guid rescueRequestId,
        string status,
        CancellationToken cancellationToken = default);
}
