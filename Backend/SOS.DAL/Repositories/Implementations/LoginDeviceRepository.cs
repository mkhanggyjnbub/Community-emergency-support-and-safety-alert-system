using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class LoginDeviceRepository(SosDbContext dbContext)
    : GenericRepository<LoginDevice>(dbContext), ILoginDeviceRepository
{
    // Discover the owner without tracking; re-read inside the owner transaction before rotating.
    public Task<LoginDevice?> FindByRefreshHashAsync(string hash, CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking().FirstOrDefaultAsync(d => d.RefreshTokenHash == hash, cancellationToken);

    public Task<LoginDevice?> FindLatestActiveMobileAsync(Guid ownerId, DateTime now, CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking()
            .Where(device => device.AppUserId == ownerId && device.RevokedAt == null && device.ExpiresAt > now
                && (device.Platform == "android" || device.Platform == "ios"))
            .OrderByDescending(device => device.CreatedAt)
            .ThenByDescending(device => device.LoginDeviceId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task RevokeAllAsync(Guid ownerId, bool isStaff, DateTime now, CancellationToken cancellationToken = default)
    {
        var devices = await Entities.Where(d => (isStaff ? d.StaffId == ownerId : d.AppUserId == ownerId)
            && d.RevokedAt == null).ToListAsync(cancellationToken);
        foreach (var device in devices)
        {
            device.RevokedAt = now;
            device.PushToken = null;
            device.PushTokenUpdatedAt = null;
        }
    }

    public async Task<bool> SetPushTokenAsync(Guid sessionId, Guid ownerId, bool isStaff, string token,
        DateTime updatedAt, CancellationToken cancellationToken = default)
    {
        await using var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);
        var device = await Entities.FirstOrDefaultAsync(item => item.LoginDeviceId == sessionId &&
            item.RevokedAt == null && item.ExpiresAt > updatedAt &&
            (!isStaff || item.Platform == "android" || item.Platform == "ios") &&
            (isStaff ? item.StaffId == ownerId : item.AppUserId == ownerId), cancellationToken);
        if (device is null) return false;
        // An FCM token identifies one app installation. Rebinding it must stop
        // a previous account on that installation from receiving future pushes.
        await Entities.Where(item => item.PushToken == token && item.LoginDeviceId != sessionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.PushToken, (string?)null)
                .SetProperty(item => item.PushTokenUpdatedAt, (DateTime?)null), cancellationToken);
        device.PushToken = token;
        device.PushTokenUpdatedAt = updatedAt;
        await DbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<string>> GetActiveStaffPushTokensAsync(Guid staffId, DateTime at,
        CancellationToken cancellationToken = default) =>
        await Entities.AsNoTracking()
            .Where(device => device.StaffId == staffId && device.Staff!.Status == "active"
                && device.RevokedAt == null && device.ExpiresAt > at && device.PushToken != null
                && (device.Platform == "android" || device.Platform == "ios"))
            .Select(device => device.PushToken!)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<bool> ClearPushTokenAsync(Guid sessionId, Guid ownerId, bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var device = await Entities.FirstOrDefaultAsync(item => item.LoginDeviceId == sessionId &&
            (isStaff ? item.StaffId == ownerId : item.AppUserId == ownerId) && item.RevokedAt == null, cancellationToken);
        if (device is null) return false;
        device.PushToken = null;
        device.PushTokenUpdatedAt = null;
        await DbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task ClearInvalidPushTokensAsync(IReadOnlyCollection<string> tokens,
        CancellationToken cancellationToken = default)
    {
        if (tokens.Count == 0) return;
        await Entities.Where(item => item.PushToken != null && tokens.Contains(item.PushToken))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.PushToken, (string?)null)
                .SetProperty(item => item.PushTokenUpdatedAt, (DateTime?)null), cancellationToken);
    }
}
