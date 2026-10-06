namespace SOS.Shared.Contracts.Contacts;

public sealed class ContactMutationRequest
{
    public string ContactName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
}
