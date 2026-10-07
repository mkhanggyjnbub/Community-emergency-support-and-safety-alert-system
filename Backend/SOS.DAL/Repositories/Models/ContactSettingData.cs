namespace SOS.DAL.Repositories.Models;

public sealed class ContactSettingData
{
    public Guid? ContactId { get; init; }
    public string ContactName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public bool SmsEnabled { get; init; }
    public bool CallEnabled { get; init; }
    public int PriorityOrder { get; init; }
}
