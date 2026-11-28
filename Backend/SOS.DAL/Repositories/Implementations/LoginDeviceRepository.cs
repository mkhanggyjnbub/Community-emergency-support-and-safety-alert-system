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

    public async Task RevokeAllAsync(Guid ownerId, bool isStaff, DateTime now, CancellationToken cancellationToken = default)
    {
        var devices = await Entities.Where(d => (isStaff ? d.StaffId == ownerId : d.AppUserId == ownerId)
            && d.RevokedAt == null).ToListAsync(cancellationToken);
        foreach (var device in devices) device.RevokedAt = now;
    }

    public async Task<bool> SetPushTokenAsync(Guid sessionId, Guid ownerId, bool isStaff, string token,
        DateTime updatedAt, CancellationToken cancellationToken = default)
    {
        var device = await Entities.FirstOrDefaultAsync(item => item.LoginDeviceId == sessionId &&
            item.RevokedAt == null && (isStaff ? item.StaffId == ownerId : item.AppUserId == ownerId), cancellationToken);
        if (device is null) return false;
        device.PushToken = token;
        device.PushTokenUpdatedAt = updatedAt;
        await DbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
