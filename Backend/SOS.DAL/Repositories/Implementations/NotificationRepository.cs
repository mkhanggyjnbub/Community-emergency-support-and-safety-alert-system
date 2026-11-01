using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<NotificationRecipient>> GetNotificationsByRecipientAsync(
        Guid actorId, bool isStaff, CancellationToken cancellationToken = default)
    {
        return await DbContext.NotificationRecipients
            .AsNoTracking()
            .Include(recipient => recipient.Notification)
            .Where(recipient => !recipient.IsHidden &&
                (isStaff ? recipient.StaffId == actorId : recipient.AppUserId == actorId))
            .OrderByDescending(recipient => recipient.Notification.CreatedAt)
            .ThenByDescending(recipient => recipient.NotificationId)
            .ToListAsync(cancellationToken);
    }

    public Task<NotificationRecipient?> GetRecipientNotificationAsync(
        Guid notificationId, Guid actorId, bool isStaff,
        CancellationToken cancellationToken = default)
    {
        return DbContext.NotificationRecipients
            .Include(recipient => recipient.Notification)
                .ThenInclude(notification => notification.CreatedByAppUser)
            .FirstOrDefaultAsync(recipient =>
                recipient.NotificationId == notificationId &&
                !recipient.IsHidden &&
                (isStaff ? recipient.StaffId == actorId : recipient.AppUserId == actorId),
                cancellationToken);
    }
}
