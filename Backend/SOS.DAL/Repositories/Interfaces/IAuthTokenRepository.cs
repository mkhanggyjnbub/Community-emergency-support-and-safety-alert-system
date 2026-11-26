using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IAuthTokenRepository : IGenericRepository<AuthToken>
{
    Task<AuthToken?> FindLatestAsync(Guid ownerId, bool isStaff, string purpose,
        CancellationToken cancellationToken = default);
    Task<bool> WasRegistrationChallengeRevokedWithAccountUpdateAsync(Guid userId, string purpose,
        CancellationToken cancellationToken = default);
    Task InvalidateAsync(Guid ownerId, bool isStaff, string purpose, DateTime now,
        CancellationToken cancellationToken = default);
    Task<AuthToken?> FindLatestByContextAsync(Guid ownerId, string purpose, Guid contextId,
        CancellationToken cancellationToken = default);
    Task InvalidateByContextAsync(Guid ownerId, string purpose, Guid contextId, DateTime now,
        CancellationToken cancellationToken = default);
}
