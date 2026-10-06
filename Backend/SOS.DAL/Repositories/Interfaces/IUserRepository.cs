using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IUserRepository : IGenericRepository<AppUser>
{
    Task<IReadOnlyList<AppUser>> GetUsersAsync(
        string? role,
        string? status,
        string? search,
        bool? ekyc,
        CancellationToken cancellationToken = default);

    IQueryable<AppUser> GetUsersQuery();

    Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default);
}
