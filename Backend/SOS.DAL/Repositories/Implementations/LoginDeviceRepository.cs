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
}
