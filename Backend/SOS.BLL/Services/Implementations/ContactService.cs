using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories;
using SOS.Shared.Contracts.Contacts;

namespace SOS.BLL.Services.Implementations;

public sealed class ContactService : IContactService
{
    private readonly IContactRepository _contacts;

    public ContactService(IContactRepository contacts)
    {
        _contacts = contacts;
    }

    public async Task<ContactResponse> CreateContactAsync(
        Guid userId, ContactMutationRequest request, CancellationToken cancellationToken = default)
    {
        HashSet<Guid> existingIds = [];
        var result = await MutateContactsAsync(userId, contacts =>
        {
            existingIds = contacts.Where(item => item.ContactId.HasValue)
                .Select(item => item.ContactId!.Value).ToHashSet();
            contacts.Add(new ContactSettingItem
            {
                ContactName = request.ContactName,
                PhoneNumber = request.PhoneNumber
            });
        }, cancellationToken);
        return result.Contacts.Single(item => !existingIds.Contains(item.ContactId));
    }

    public async Task<ContactResponse> UpdateContactAsync(
        Guid userId, Guid contactId, ContactMutationRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await MutateContactsAsync(userId, contacts =>
        {
            var index = contacts.FindIndex(item => item.ContactId == contactId);
            if (index < 0) throw new KeyNotFoundException("Contact not found.");
            var current = contacts[index];
            contacts[index] = new ContactSettingItem
            {
                ContactId = contactId,
                ContactName = request.ContactName,
                PhoneNumber = request.PhoneNumber,
                SmsEnabled = current.SmsEnabled,
                CallEnabled = current.CallEnabled,
                ShareLocation = current.ShareLocation,
                PriorityOrder = current.PriorityOrder
            };
        }, cancellationToken);
        return result.Contacts.Single(item => item.ContactId == contactId);
    }

    public async Task DeleteContactAsync(
        Guid userId, Guid contactId, CancellationToken cancellationToken = default)
    {
        await MutateContactsAsync(userId, contacts =>
        {
            if (contacts.RemoveAll(item => item.ContactId == contactId) == 0)
                throw new KeyNotFoundException("Contact not found.");
        }, cancellationToken);
    }

    private async Task<ContactSettingsResponse> MutateContactsAsync(
        Guid userId, Action<List<ContactSettingItem>> mutation,
        CancellationToken cancellationToken)
    {
        var snapshot = await _contacts.GetSettingsAsync(userId, cancellationToken);
        if (snapshot.User is null) throw new KeyNotFoundException("User not found.");
        var contacts = snapshot.Contacts.Select(item => new ContactSettingItem
        {
            ContactId = item.ContactId,
            ContactName = item.ContactName,
            PhoneNumber = ContactSettingValidator.ToLocalPhone(item.PhoneNumber),
            SmsEnabled = item.SmsEnabled,
            CallEnabled = item.CallEnabled,
            ShareLocation = item.ShareLocation,
            PriorityOrder = item.PriorityOrder
        }).ToList();
        mutation(contacts);
        var priority = 0;
        var normalized = contacts.Select(item => new ContactSettingItem
        {
            ContactId = item.ContactId,
            ContactName = item.ContactName,
            PhoneNumber = item.PhoneNumber,
            SmsEnabled = item.SmsEnabled,
            CallEnabled = item.CallEnabled,
            ShareLocation = item.ShareLocation,
            PriorityOrder = ++priority
        }).ToList();
        return await SaveSettingsAsync(userId, new SaveContactSettingsRequest
        {
            SettingsUpdatedAt = snapshot.User.SosSettingsUpdatedAt,
            SmsContent = snapshot.User.ContentTemplate,
            Contacts = normalized
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<ContactResponse>> GetContactsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A user ID is required.", nameof(userId));
        }

        var contacts = await _contacts.GetByOwnerAsync(userId, cancellationToken);
        return contacts.Select(Map).ToList();
    }

    public async Task<ContactSettingsResponse> GetSettingsAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _contacts.GetSettingsAsync(userId, cancellationToken);
        if (snapshot.User is null) throw new KeyNotFoundException("User not found.");
        return ToResponse(snapshot.User, snapshot.Contacts);
    }

    public async Task<ContactSettingsResponse> SaveSettingsAsync(
        Guid userId, SaveContactSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalized = ContactSettingValidator.Validate(request);
        var snapshot = await _contacts.SaveSettingsAsync(userId, request.SettingsUpdatedAt,
            request.SmsContent.Trim(), normalized.Select(item => new ContactSettingsWrite(
                item.ContactId, item.ContactName, item.PhoneNumber, item.SmsEnabled,
                item.CallEnabled, item.ShareLocation, item.PriorityOrder)).ToList(), cancellationToken);
        return ToResponse(snapshot.User, snapshot.Contacts);
    }

    private static ContactSettingsResponse ToResponse(
        SOS.DAL.Entities.AppUser user, IReadOnlyList<SOS.DAL.Entities.Contact> contacts) => new()
    {
        Contacts = contacts.Select(Map).ToList(),
        SmsContent = user.ContentTemplate,
        SettingsUpdatedAt = user.SosSettingsUpdatedAt
    };

    private static ContactResponse Map(SOS.DAL.Entities.Contact contact) => new()
        {
            ContactId = contact.ContactId,
            ContactName = contact.ContactName,
            PhoneNumber = ContactSettingValidator.ToLocalPhone(contact.PhoneNumber),
            Email = contact.Email,
            NotifyOnSos = contact.NotifyOnSos,
            ShareLocation = contact.ShareLocation,
            SmsEnabled = contact.SmsEnabled,
            CallEnabled = contact.CallEnabled,
            PriorityOrder = contact.PriorityOrder,
            UpdatedAt = contact.UpdatedAt
        };
}
