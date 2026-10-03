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
    // The current database has no channel columns. The marker distinguishes packed
    // channel settings from legacy priority values without rewriting existing rows.
    private const int EncodedPriorityMarker = 1 << 30;
    private const int SmsFlag = 1;
    private const int CallFlag = 2;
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
        foreach (var contact in contacts) DecodeChannels(contact);
        return contacts.OrderBy(contact => contact.CallEnabled ? contact.PriorityOrder : int.MaxValue)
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
            contact.PriorityOrder = EncodeChannels(item);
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

    private static int EncodeChannels(ContactSettingItem item)
    {
        if (item.PriorityOrder > (int.MaxValue - EncodedPriorityMarker - 3) / 4)
            throw new ArgumentException("Call priority is too large.");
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
            contact.PriorityOrder = contact.CallEnabled
                ? (storedPriority & ~EncodedPriorityMarker) >> 2 : 0;
            return;
        }

        // Legacy rows only recorded general SOS notification and a call order.
        contact.SmsEnabled = contact.NotifyOnSos;
        contact.CallEnabled = storedPriority > 0;
        contact.PriorityOrder = contact.CallEnabled ? storedPriority : 0;
    }
}
