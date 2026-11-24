using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class SupporterPresenceService(
    ISupporterPresenceRepository presences,
    TimeProvider timeProvider) : ISupporterPresenceService
{
    public static readonly TimeSpan OnlineTtl = TimeSpan.FromSeconds(90);

    public Task ConnectedAsync(
        Guid supporterUserId,
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        Validate(supporterUserId, connectionId);
        return presences.MarkConnectedAsync(
            supporterUserId,
            connectionId,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
    }

    public Task HeartbeatAsync(
        Guid supporterUserId,
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        Validate(supporterUserId, connectionId);
        return presences.MarkHeartbeatAsync(
            supporterUserId,
            connectionId,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
    }

    public Task DisconnectedAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
            throw new ArgumentException("A SignalR connection is required.", nameof(connectionId));
        return presences.MarkDisconnectedAsync(
            connectionId,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, SupporterPresenceStatus>> GetStatusesAsync(
        IReadOnlyCollection<Guid> supporterUserIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(supporterUserIds);
        var ids = supporterUserIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        var online = await presences.GetOnlineSupportersAsync(
            ids,
            timeProvider.GetUtcNow().UtcDateTime - OnlineTtl,
            cancellationToken);
        return ids.ToDictionary(
            id => id,
            id =>
            {
                var isOnline = online.TryGetValue(id, out var lastSeenAt);
                return new SupporterPresenceStatus(
                    id,
                    isOnline,
                    isOnline
                        ? new DateTimeOffset(DateTime.SpecifyKind(lastSeenAt, DateTimeKind.Utc))
                        : null);
            });
    }

    private static void Validate(Guid supporterUserId, string connectionId)
    {
        if (supporterUserId == Guid.Empty)
            throw new ArgumentException("A Supporter account is required.", nameof(supporterUserId));
        if (string.IsNullOrWhiteSpace(connectionId))
            throw new ArgumentException("A SignalR connection is required.", nameof(connectionId));
    }
}
