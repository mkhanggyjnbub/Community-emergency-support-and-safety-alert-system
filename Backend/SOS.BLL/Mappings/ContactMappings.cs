using SOS.BLL.DTOs.Contacts;
using SOS.BLL.Validators;
using SOS.DAL.Entities;

namespace SOS.BLL.Mappings;

internal static class ContactMappings
{
    public static ContactSettingsResponse ToSettingsResponse(
        this AppUser user,
        IReadOnlyList<Contact> contacts) => new()
    {
        Contacts = contacts.Select(contact => contact.ToResponse()).ToList(),
        SmsContent = user.ContentTemplate,
        SettingsUpdatedAt = user.SosSettingsUpdatedAt
    };

    public static ContactResponse ToResponse(this Contact contact) => new()
    {
        ContactId = contact.ContactId,
        ContactName = contact.ContactName,
        PhoneNumber = ContactSettingValidator.ToLocalPhone(contact.PhoneNumber),
        Email = contact.Email,
        NotifyOnSos = contact.NotifyOnSos,
        ShareLocation = contact.ShareLocation,
        SmsEnabled = contact.SmsEnabled,
        CallEnabled = contact.CallEnabled,
        PriorityOrder = contact.CallEnabled ? contact.PriorityOrder : 0,
        UpdatedAt = contact.UpdatedAt
    };
}
