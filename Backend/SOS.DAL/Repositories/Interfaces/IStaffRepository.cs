using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Interfaces;

public interface IStaffRepository : IGenericRepository<Staff>
{
    Task<IReadOnlyList<Staff>> GetStaffsAsync(
        string? role,
        string? status,
        string? search,
        CancellationToken cancellationToken = default);

    IQueryable<Staff> GetStaffsQuery();

    Task<Staff?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default);
}
