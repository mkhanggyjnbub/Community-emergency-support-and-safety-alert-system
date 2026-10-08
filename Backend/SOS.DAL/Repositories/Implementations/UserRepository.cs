using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class UserRepository : GenericRepository<AppUser>, IUserRepository
{
    public UserRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<AppUser>> GetUsersAsync(
        string? role,
        string? status,
        string? search,
        bool? ekyc,
        CancellationToken cancellationToken = default)
    {
        var query = Entities.AsNoTracking().Include(u => u.EkycVerifications).AsQueryable();

        if (!string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(u => u.UserType == role);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(u => u.Status == status);
        }
        else
        {
            query = query.Where(u => u.Status != "deleted");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(u => u.FullName.Contains(search) || u.Email.Contains(search) || u.ConnectionCode.Contains(search));
        }

        if (ekyc.HasValue)
        {
            if (ekyc.Value)
            {
                query = query.Where(u => u.EkycVerifications.Any(e => e.Status == "approved"));
            }
            else
            {
                query = query.Where(u => !u.EkycVerifications.Any(e => e.Status == "approved"));
            }
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        return await Entities.AsNoTracking()
            .Include(u => u.EkycVerifications)
            .Include(u => u.SupporterPerformance)
            .FirstOrDefaultAsync(u => u.ConnectionCode == code, cancellationToken);
    }

    public IQueryable<AppUser> GetUsersQuery()
    {
        return Entities.AsNoTracking().Include(u => u.EkycVerifications).AsQueryable();
    }
}
