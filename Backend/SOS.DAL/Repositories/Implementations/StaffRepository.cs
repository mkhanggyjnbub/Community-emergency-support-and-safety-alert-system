using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class StaffRepository : GenericRepository<Staff>, IStaffRepository
{
    public StaffRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<Staff>> GetStaffsAsync(
        string? role,
        string? status,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = Entities.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(s => s.Position == role);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(s => s.Status == status);
        }
        else
        {
            query = query.Where(s => s.Status != "deleted");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(s => s.FullName.Contains(search) || s.Email.Contains(search) || s.StaffCode.Contains(search));
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<Staff?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        return await Entities.AsNoTracking()
            .FirstOrDefaultAsync(s => s.StaffCode == code, cancellationToken);
    }

    public IQueryable<Staff> GetStaffsQuery()
    {
        return Entities.AsNoTracking().AsQueryable();
    }
}
