using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<IReadOnlyList<NotificationRecipient>> GetNotificationsByRecipientAsync(
        Guid actorId, bool isStaff, CancellationToken cancellationToken = default);

    Task<NotificationRecipient?> GetRecipientNotificationAsync(
        Guid notificationId, Guid actorId, bool isStaff,
        CancellationToken cancellationToken = default);

    void DeleteRecipient(NotificationRecipient recipient);

    Task<IReadOnlyList<Notification>> GetCreatedNotificationsAsync(
        Guid staffId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<Notification?> GetCreatedNotificationAsync(
        Guid notificationId, Guid staffId, bool tracking,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<(IReadOnlyList<Guid> AppUserIds, IReadOnlyList<Guid> StaffIds)> ResolveTargetsAsync(
        IReadOnlyCollection<string> audiences, string? provinceCode,
        string? communeCode, string? canonicalAddress,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<Notification>> ClaimDueScheduledAsync(
        DateTime utcNow, int batchSize, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    Task<IReadOnlyList<string>> GetActivePushTokensAsync(
        IReadOnlyCollection<Guid> appUserIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
