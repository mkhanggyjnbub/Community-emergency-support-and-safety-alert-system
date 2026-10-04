using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Contracts.Contacts;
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
<<<<<<< HEAD
        foreach (var contact in contacts) DecodeChannels(contact);
        return contacts.OrderBy(contact => contact.PriorityOrder > 0 ? contact.PriorityOrder : int.MaxValue)
=======
        return contacts.OrderBy(contact => contact.CallEnabled ? contact.PriorityOrder : int.MaxValue)
>>>>>>> 35a296b833037c44b58dfc176ac520845ac13b7c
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
        IReadOnlyList<ContactSettingItem> contacts,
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
                    ShareLocation = false,
                    CreatedAt = now
                };
            contact.ContactName = item.ContactName;
            contact.PhoneNumber = item.PhoneNumber;
            contact.NotifyOnSos = item.SmsEnabled || item.CallEnabled;
            contact.SmsEnabled = item.SmsEnabled;
            contact.CallEnabled = item.CallEnabled;
            contact.PriorityOrder = item.CallEnabled ? item.PriorityOrder : 0;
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

<<<<<<< HEAD
    private static int EncodeChannels(ContactSettingItem item)
    {
        if (item.PriorityOrder > (int.MaxValue - EncodedPriorityMarker - 3) / 4)
            throw new ArgumentException("Contact priority is too large.");
        return EncodedPriorityMarker | (item.PriorityOrder << 2)
            | (item.SmsEnabled ? SmsFlag : 0)
            | (item.CallEnabled ? CallFlag : 0);
    }

    private static void DecodeChannels(Contact contact)
    {
        var storedPriority = contact.PriorityOrder;
        if ((storedPriority & EncodedPriorityMarker) != 0)
        {
            contact.SmsEnabled = (storedPriority & SmsFlag) != 0;
            contact.CallEnabled = (storedPriority & CallFlag) != 0;
            contact.PriorityOrder = (storedPriority & ~EncodedPriorityMarker) >> 2;
            return;
        }

        // Legacy rows only recorded general SOS notification and a call order.
        contact.SmsEnabled = contact.NotifyOnSos;
        contact.CallEnabled = storedPriority > 0;
        contact.PriorityOrder = contact.CallEnabled ? storedPriority : 0;
    }
=======
>>>>>>> 35a296b833037c44b58dfc176ac520845ac13b7c
}
