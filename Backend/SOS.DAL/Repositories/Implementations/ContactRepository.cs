using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories;
using System.Data;
using Npgsql;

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
        var contacts = await _dbContext.Contacts
            .AsNoTracking()
            .Where(contact => contact.OwnerUserId == ownerUserId)
            .ToListAsync(cancellationToken);

        return contacts.OrderBy(contact => contact.PriorityOrder > 0
                ? contact.PriorityOrder
                : int.MaxValue)
            .ThenBy(contact => contact.ContactName)
            .ThenBy(contact => contact.ContactId)
            .ToList();
    }

    public async Task<(AppUser? User, IReadOnlyList<Contact> Contacts)> GetSettingsAsync(
        Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.AppUsers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.AppUserId == ownerUserId, cancellationToken);
        var contacts = await GetByOwnerAsync(ownerUserId, cancellationToken);
        return (user, contacts);
    }

    public async Task<(AppUser User, IReadOnlyList<Contact> Contacts)> SaveSettingsAsync(
        Guid ownerUserId, DateTime expectedUpdatedAt, string smsContent,
        IReadOnlyList<ContactSettingsWrite> contacts,
        CancellationToken cancellationToken = default)
    {
        try
        {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var user = await _dbContext.AppUsers.SingleOrDefaultAsync(
            item => item.AppUserId == ownerUserId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");
        if (user.SosSettingsUpdatedAt != expectedUpdatedAt)
            throw new DBConcurrencyException("Contact settings changed. Reload and try again.");

        var saved = await _dbContext.Contacts
            .Where(item => item.OwnerUserId == ownerUserId)
            .ToListAsync(cancellationToken);
        var savedById = saved.ToDictionary(item => item.ContactId);
        var requestedIds = contacts.Where(item => item.ContactId.HasValue)
            .Select(item => item.ContactId!.Value).ToHashSet();
        if (requestedIds.Any(id => !savedById.ContainsKey(id)))
            throw new KeyNotFoundException("Contact not found.");
        _dbContext.Contacts.RemoveRange(saved.Where(item => !requestedIds.Contains(item.ContactId)));
        var now = DateTime.UtcNow;
        foreach (var item in contacts)
        {
            var contact = item.ContactId.HasValue
                ? savedById[item.ContactId.Value]
                : new Contact
                {
                    OwnerUserId = ownerUserId,
                    NotifyOnSos = item.SmsEnabled || item.CallEnabled,
                    ShareLocation = true,
                    CreatedAt = now
                };
            contact.ContactName = item.ContactName;
            contact.PhoneNumber = item.PhoneNumber;
            contact.NotifyOnSos = item.SmsEnabled || item.CallEnabled;
            contact.SmsEnabled = item.SmsEnabled;
            contact.CallEnabled = item.CallEnabled;
            // SOS SMS always includes the sender's current GPS location.
            contact.ShareLocation = true;
            contact.PriorityOrder = item.PriorityOrder;
            contact.UpdatedAt = now;
            if (!item.ContactId.HasValue) _dbContext.Contacts.Add(contact);
        }
        user.ContentTemplate = smsContent;
        user.SosSettingsUpdatedAt = now;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (user, await GetByOwnerAsync(ownerUserId, cancellationToken));
        }
        catch (PostgresException error) when (error.SqlState == "40001")
        {
            throw new DBConcurrencyException("Contact settings changed. Reload and try again.", error);
        }
    }

}
