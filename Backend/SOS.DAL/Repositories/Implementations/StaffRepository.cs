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
}
