using SOS.Shared.Contracts.Contacts;

namespace SOS.BLL.Services.Interfaces;

public interface IContactService
{
    Task<IReadOnlyList<ContactResponse>> GetContactsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
