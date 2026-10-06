namespace SOS.Shared.Contracts.Contacts;

public sealed class ContactSettingsResponse
{
    public IReadOnlyList<ContactResponse> Contacts { get; init; } = [];
    public string SmsContent { get; init; } = string.Empty;
    public DateTime SettingsUpdatedAt { get; init; }
    public int SmsSelectedCount => Contacts.Count(contact => contact.SmsEnabled);
    public int CallSelectedCount => Contacts.Count(contact => contact.CallEnabled);
}

public sealed class SaveContactSettingsRequest
{
    public DateTime SettingsUpdatedAt { get; init; }
    public string SmsContent { get; init; } = string.Empty;
    public List<ContactSettingItem> Contacts { get; init; } = [];
}

public sealed class ContactSettingItem
{
    public Guid? ContactId { get; init; }
    public string ContactName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public bool SmsEnabled { get; init; }
    public bool CallEnabled { get; init; }
    public bool? ShareLocation { get; init; }
    public int PriorityOrder { get; init; }
}
