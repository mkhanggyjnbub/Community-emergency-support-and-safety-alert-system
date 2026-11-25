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

    public Task<bool> WasRegistrationChallengeRevokedWithAccountUpdateAsync(Guid userId, string purpose,
        CancellationToken cancellationToken = default) => DbContext.Database.SqlQuery<bool>($"""
            SELECT EXISTS (
                SELECT 1
                FROM app_user AS account
                JOIN LATERAL (
                    SELECT token.xmin AS row_transaction, token.used_at
                    FROM auth_token AS token
                    WHERE token.app_user_id = account.app_user_id AND token.purpose = {purpose}
                    ORDER BY token.created_at DESC, token.token_id DESC
                    LIMIT 1
                ) AS challenge ON challenge.row_transaction = account.xmin
                WHERE account.app_user_id = {userId}
                  AND account.status IN ('suspended', 'deleted')
                  AND account.xmin::text NOT IN ('0', '1', '2')
                  AND challenge.used_at IS NOT NULL
            ) AS "Value"
            """).SingleAsync(cancellationToken);

    public async Task InvalidateAsync(Guid ownerId, bool isStaff, string purpose, DateTime now,
        CancellationToken cancellationToken = default)
    {
        var tokens = await Entities.Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId)
            && t.Purpose == purpose && t.UsedAt == null).ToListAsync(cancellationToken);
        foreach (var token in tokens) token.UsedAt = now;
    }

    public Task<AuthToken?> FindLatestByContextAsync(Guid ownerId, string purpose, Guid contextId,
        CancellationToken cancellationToken = default) => Entities
        .Where(t => t.AppUserId == ownerId && t.Purpose == purpose && t.ContextId == contextId)
        .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TokenId)
        .FirstOrDefaultAsync(cancellationToken);

    public async Task InvalidateByContextAsync(Guid ownerId, string purpose, Guid contextId, DateTime now,
        CancellationToken cancellationToken = default)
    {
        var tokens = await Entities.Where(t => t.AppUserId == ownerId && t.Purpose == purpose
            && t.ContextId == contextId && t.UsedAt == null).ToListAsync(cancellationToken);
        foreach (var token in tokens) token.UsedAt = now;
    }
}
