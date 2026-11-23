using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SupporterPresenceRepository(SosDbContext dbContext)
    : ISupporterPresenceRepository
{
    public async Task MarkConnectedAsync(
        Guid supporterUserId,
        string connectionId,
        DateTime connectedAt,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.SupporterPresences.SingleOrDefaultAsync(
            presence => presence.ConnectionId == connectionId,
            cancellationToken);
        if (existing is null)
        {
            await dbContext.SupporterPresences.AddAsync(new SupporterPresence
            {
                PresenceId = Guid.CreateVersion7(),
                SupporterUserId = supporterUserId,
                ConnectionId = connectionId,
                ConnectedAt = connectedAt,
                LastHeartbeatAt = connectedAt
            }, cancellationToken);
        }
        else
        {
            existing.SupporterUserId = supporterUserId;
            existing.ConnectedAt = connectedAt;
            existing.LastHeartbeatAt = connectedAt;
            existing.DisconnectedAt = null;
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkHeartbeatAsync(
        Guid supporterUserId,
        string connectionId,
        DateTime heartbeatAt,
        CancellationToken cancellationToken = default)
    {
        await dbContext.SupporterPresences
            .Where(presence => presence.ConnectionId == connectionId &&
                presence.SupporterUserId == supporterUserId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(presence => presence.LastHeartbeatAt, heartbeatAt)
                .SetProperty(presence => presence.DisconnectedAt, (DateTime?)null),
                cancellationToken);
    }

    public async Task MarkDisconnectedAsync(
        string connectionId,
        DateTime disconnectedAt,
        CancellationToken cancellationToken = default)
    {
        await dbContext.SupporterPresences
            .Where(presence => presence.ConnectionId == connectionId &&
                presence.DisconnectedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(presence => presence.DisconnectedAt, disconnectedAt),
                cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, DateTime>> GetOnlineSupportersAsync(
        IReadOnlyCollection<Guid> supporterUserIds,
        DateTime heartbeatThreshold,
        CancellationToken cancellationToken = default)
    {
        if (supporterUserIds.Count == 0) return new Dictionary<Guid, DateTime>();
        var ids = supporterUserIds.Distinct().ToArray();
        return await dbContext.SupporterPresences
            .AsNoTracking()
            .Where(presence => ids.Contains(presence.SupporterUserId) &&
                presence.DisconnectedAt == null &&
                presence.LastHeartbeatAt >= heartbeatThreshold)
            .GroupBy(presence => presence.SupporterUserId)
            .Select(group => new
            {
                SupporterUserId = group.Key,
                LastHeartbeatAt = group.Max(presence => presence.LastHeartbeatAt)
            })
            .ToDictionaryAsync(
                item => item.SupporterUserId,
                item => item.LastHeartbeatAt,
                cancellationToken);
    }
}
