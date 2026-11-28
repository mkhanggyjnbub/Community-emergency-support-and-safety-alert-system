namespace SOS.DAL.Repositories.Interfaces;

public interface ISupporterPresenceRepository
{
    Task MarkConnectedAsync(
        Guid supporterUserId,
        string connectionId,
        DateTime connectedAt,
        CancellationToken cancellationToken = default);

    Task MarkHeartbeatAsync(
        Guid supporterUserId,
        string connectionId,
        DateTime heartbeatAt,
        CancellationToken cancellationToken = default);

    Task MarkDisconnectedAsync(
        string connectionId,
        DateTime disconnectedAt,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, DateTime>> GetOnlineSupportersAsync(
        IReadOnlyCollection<Guid> supporterUserIds,
        DateTime heartbeatThreshold,
        CancellationToken cancellationToken = default);
}
