using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IContactRepository
{
    Task<IReadOnlyList<Contact>> GetByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);
}
