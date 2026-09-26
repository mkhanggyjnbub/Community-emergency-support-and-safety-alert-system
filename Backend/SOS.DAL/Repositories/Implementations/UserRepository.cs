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
}
