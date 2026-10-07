using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IContactRepository
{
    Task<IReadOnlyList<Contact>> GetByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<(AppUser? User, IReadOnlyList<Contact> Contacts)> GetSettingsAsync(
        Guid ownerUserId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<(AppUser User, IReadOnlyList<Contact> Contacts)> SaveSettingsAsync(
        Guid ownerUserId, DateTime expectedUpdatedAt, string smsContent,
        IReadOnlyList<ContactSettingData> contacts,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
