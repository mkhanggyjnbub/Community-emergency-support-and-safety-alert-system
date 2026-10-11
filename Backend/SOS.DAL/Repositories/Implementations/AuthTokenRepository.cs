using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class AuthTokenRepository(SosDbContext dbContext)
    : GenericRepository<AuthToken>(dbContext), IAuthTokenRepository
{
    public Task<AuthToken?> FindLatestAsync(Guid ownerId, bool isStaff, string purpose,
        CancellationToken cancellationToken = default) => Entities
        .Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId) && t.Purpose == purpose)
        .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TokenId)
        .FirstOrDefaultAsync(cancellationToken);

    public async Task InvalidateAsync(Guid ownerId, bool isStaff, string purpose, DateTime now,
        CancellationToken cancellationToken = default)
    {
        var tokens = await Entities.Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId)
            && t.Purpose == purpose && t.UsedAt == null).ToListAsync(cancellationToken);
        foreach (var token in tokens) token.UsedAt = now;
    }
}
