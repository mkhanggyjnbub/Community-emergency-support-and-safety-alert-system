using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class DatabaseHealthRepository : IDatabaseHealthRepository
{
    private readonly SosDbContext _dbContext;

    public DatabaseHealthRepository(SosDbContext dbContext) =>
        _dbContext = dbContext;

    public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default) =>
        _dbContext.Database.CanConnectAsync(cancellationToken);
}
