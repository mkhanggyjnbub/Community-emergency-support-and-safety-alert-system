using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<IReadOnlyList<NotificationRecipient>> GetNotificationsByRecipientAsync(
        Guid actorId, bool isStaff, CancellationToken cancellationToken = default);

    Task<NotificationRecipient?> GetRecipientNotificationAsync(
        Guid notificationId, Guid actorId, bool isStaff,
        CancellationToken cancellationToken = default);
}
