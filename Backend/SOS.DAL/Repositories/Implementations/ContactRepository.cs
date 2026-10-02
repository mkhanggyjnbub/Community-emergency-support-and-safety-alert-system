using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class ContactRepository : IContactRepository
{
    private readonly SosDbContext _dbContext;

    public ContactRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Contact>> GetByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Contacts
            .AsNoTracking()
            .Where(contact => contact.OwnerUserId == ownerUserId)
            .OrderBy(contact => contact.PriorityOrder)
            .ThenBy(contact => contact.ContactName)
            .ThenBy(contact => contact.ContactId)
            .ToListAsync(cancellationToken);
    }
}
