namespace SOS.Shared.Contracts.Contacts;

public sealed class ContactResponse
{
    public Guid ContactId { get; init; }
    public string ContactName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? Email { get; init; }
    public bool NotifyOnSos { get; init; }
    public bool ShareLocation { get; init; }
    public bool SmsEnabled { get; init; }
    public bool CallEnabled { get; init; }
    public int PriorityOrder { get; init; }
    public DateTime UpdatedAt { get; init; }
}
