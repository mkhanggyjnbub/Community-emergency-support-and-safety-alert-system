using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Contracts.Contacts;

namespace SOS.BLL.Services.Implementations;

public sealed class ContactService : IContactService
{
    private readonly IContactRepository _contacts;

    public ContactService(IContactRepository contacts)
    {
        _contacts = contacts;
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
        return contacts.Select(contact => new ContactResponse
        {
            ContactId = contact.ContactId,
            ContactName = contact.ContactName,
            PhoneNumber = contact.PhoneNumber,
            Email = contact.Email,
            NotifyOnSos = contact.NotifyOnSos,
            PriorityOrder = contact.PriorityOrder,
            UpdatedAt = contact.UpdatedAt
        }).ToList();
    }
}
