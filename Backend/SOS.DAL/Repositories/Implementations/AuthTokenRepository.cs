using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public class AuthTokenRepository : GenericRepository<AuthToken>, IAuthTokenRepository
{
    public AuthTokenRepository(SosDbContext dbContext) : base(dbContext)
    {
    }
}
