using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface ILoginDeviceRepository : IGenericRepository<LoginDevice>
{
    Task<LoginDevice?> FindByRefreshHashAsync(string hash, CancellationToken cancellationToken = default);
    Task RevokeAllAsync(Guid ownerId, bool isStaff, DateTime now, CancellationToken cancellationToken = default);
}
