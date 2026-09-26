using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class RescueRepository : GenericRepository<RescueRequest>, IRescueRepository
{
    public RescueRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }
}
