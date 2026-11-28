namespace SOS.BLL.Services.Interfaces;

public sealed record SupporterPresenceStatus(
    Guid SupporterUserId,
    bool IsOnline,
    DateTimeOffset? LastSeenAt);

public interface ISupporterPresenceService
{
    Task ConnectedAsync(
        Guid supporterUserId,
        string connectionId,
        CancellationToken cancellationToken = default);

    Task HeartbeatAsync(
        Guid supporterUserId,
        string connectionId,
        CancellationToken cancellationToken = default);

    Task DisconnectedAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, SupporterPresenceStatus>> GetStatusesAsync(
        IReadOnlyCollection<Guid> supporterUserIds,
        CancellationToken cancellationToken = default);
}
