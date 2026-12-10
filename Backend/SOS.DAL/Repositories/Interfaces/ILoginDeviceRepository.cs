using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ILoginDeviceRepository : IGenericRepository<LoginDevice>
{
    Task<LoginDevice?> FindByRefreshHashAsync(string hash, CancellationToken cancellationToken = default);
    Task<LoginDevice?> FindLatestActiveMobileAsync(Guid ownerId, DateTime now,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task RevokeAllAsync(Guid ownerId, bool isStaff, DateTime now, CancellationToken cancellationToken = default);
    Task<bool> SetPushTokenAsync(Guid sessionId, Guid ownerId, bool isStaff, string token,
        DateTime updatedAt, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<IReadOnlyList<string>> GetActiveStaffPushTokensAsync(Guid staffId, DateTime at,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<bool> ClearPushTokenAsync(Guid sessionId, Guid ownerId, bool isStaff,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task ClearInvalidPushTokensAsync(IReadOnlyCollection<string> tokens,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
