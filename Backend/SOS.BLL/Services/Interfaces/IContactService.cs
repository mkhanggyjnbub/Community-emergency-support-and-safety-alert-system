using SOS.Shared.Contracts.Contacts;

namespace SOS.BLL.Services.Interfaces;

public interface IContactService
{
    Task<ContactResponse> CreateContactAsync(Guid userId, ContactMutationRequest request,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task<ContactResponse> UpdateContactAsync(Guid userId, Guid contactId, ContactMutationRequest request,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    Task DeleteContactAsync(Guid userId, Guid contactId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    Task<IReadOnlyList<ContactResponse>> GetContactsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ContactSettingsResponse> GetSettingsAsync(
        Guid userId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<ContactSettingsResponse> SaveSettingsAsync(
        Guid userId, SaveContactSettingsRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
