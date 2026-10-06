namespace SOS.DAL.Repositories;

public sealed record ContactSettingsWrite(
    Guid? ContactId,
    string ContactName,
    string? PhoneNumber,
    bool SmsEnabled,
    bool CallEnabled,
    bool? ShareLocation,
    int PriorityOrder);
