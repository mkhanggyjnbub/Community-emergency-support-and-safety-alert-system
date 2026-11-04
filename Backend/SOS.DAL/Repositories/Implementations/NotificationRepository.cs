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
                .ThenInclude(notification => notification.CreatedByStaff)
            .Include(recipient => recipient.Notification)
                .ThenInclude(notification => notification.CreatedByAppUser)
            .Where(recipient => !recipient.IsHidden &&
                recipient.Notification.LifecycleStatus == "sent" &&
                (isStaff
                    ? recipient.StaffId == actorId &&
                      !(recipient.Notification.CreatedByStaffId == actorId &&
                        (recipient.Notification.NotificationType == "normal" ||
                         recipient.Notification.NotificationType == "emergency"))
                    : recipient.AppUserId == actorId))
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
            .Include(recipient => recipient.Notification)
                .ThenInclude(notification => notification.CreatedByStaff)
            .FirstOrDefaultAsync(recipient =>
                recipient.NotificationId == notificationId &&
                !recipient.IsHidden &&
                recipient.Notification.LifecycleStatus == "sent" &&
                (isStaff
                    ? recipient.StaffId == actorId &&
                      !(recipient.Notification.CreatedByStaffId == actorId &&
                        (recipient.Notification.NotificationType == "normal" ||
                         recipient.Notification.NotificationType == "emergency"))
                    : recipient.AppUserId == actorId),
                cancellationToken);
    }

    public void DeleteRecipient(NotificationRecipient recipient) =>
        DbContext.NotificationRecipients.Remove(recipient);

    public async Task<IReadOnlyList<Notification>> GetCreatedNotificationsAsync(
        Guid staffId, CancellationToken cancellationToken = default) =>
        await Entities.AsNoTracking()
            .Include(notification => notification.NotificationRecipients)
            .Include(notification => notification.CreatedByStaff)
            .Where(notification => notification.CreatedByStaffId == staffId &&
                !notification.IsHiddenByCreator &&
                (notification.NotificationType == "normal" || notification.NotificationType == "emergency"))
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.NotificationId)
            .ToListAsync(cancellationToken);

    public Task<Notification?> GetCreatedNotificationAsync(
        Guid notificationId, Guid staffId, bool tracking,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Notification> query = Entities
            .Include(notification => notification.NotificationRecipients)
            .Include(notification => notification.CreatedByStaff);
        if (!tracking) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(notification =>
            notification.NotificationId == notificationId && notification.CreatedByStaffId == staffId &&
            !notification.IsHiddenByCreator &&
            (notification.NotificationType == "normal" || notification.NotificationType == "emergency"),
            cancellationToken);
    }

    public async Task<(IReadOnlyList<Guid> AppUserIds, IReadOnlyList<Guid> StaffIds)> ResolveTargetsAsync(
        IReadOnlyCollection<string> audiences, string? provinceCode,
        string? communeCode, string? canonicalAddress,
        CancellationToken cancellationToken = default)
    {
        var includeCustomers = audiences.Contains("customer", StringComparer.OrdinalIgnoreCase);
        var includeSupporters = audiences.Contains("supporter", StringComparer.OrdinalIgnoreCase);
        var includeStaff = audiences.Contains("staff", StringComparer.OrdinalIgnoreCase);
        var locationFiltered = !string.IsNullOrWhiteSpace(provinceCode);

        IReadOnlyList<Guid> appUserIds = [];
        if (includeCustomers || includeSupporters)
        {
            var users = DbContext.AppUsers.AsNoTracking().Where(user =>
                user.Status == "active" &&
                ((includeCustomers && user.UserType == "Customer") ||
                 (includeSupporters && user.UserType == "Supporter" && user.SupporterStatus == "active")));
            if (locationFiltered)
            {
                if (!string.IsNullOrWhiteSpace(communeCode))
                {
                    users = users.Where(user =>
                        (user.ProvinceCode == provinceCode && user.CommuneCode == communeCode) ||
                        (user.ProvinceCode == null && user.CommuneCode == null && user.Address == canonicalAddress));
                }
                else
                {
                    var legacyPrefix = canonicalAddress + " - ";
                    users = users.Where(user => user.ProvinceCode == provinceCode ||
                        (user.ProvinceCode == null && user.Address != null && user.Address.StartsWith(legacyPrefix)));
                }
            }
            appUserIds = await users.Select(user => user.AppUserId).Distinct().ToListAsync(cancellationToken);
        }

        IReadOnlyList<Guid> staffIds = includeStaff
            ? await DbContext.Staff.AsNoTracking().Where(staff => staff.Status == "active")
                .Select(staff => staff.StaffId).Distinct().ToListAsync(cancellationToken)
            : [];
        return (appUserIds, staffIds);
    }

    public async Task<IReadOnlyList<Notification>> ClaimDueScheduledAsync(
        DateTime utcNow, int batchSize, CancellationToken cancellationToken = default)
    {
        var terminalFailureReason = "Scheduled notification delivery failed after the maximum number of attempts.";
        await Entities
            .Where(notification => notification.LifecycleStatus == "processing" &&
                notification.DeliveryAttempts >= 3 &&
                notification.ProcessingStartedAt < utcNow.AddMinutes(-1))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(notification => notification.LifecycleStatus, "failed")
                .SetProperty(notification => notification.FailedAt, utcNow)
                .SetProperty(notification => notification.FailureReason, terminalFailureReason),
                cancellationToken);

        List<Notification> claimed;
        await using (var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // Keep the long lease once recipient fan-out has started, but recover a row
            // quickly when the process stopped immediately after claiming it. Recipient
            // delivery is idempotent, while an empty recipient set proves fan-out never began.
            var staleBefore = utcNow.AddMinutes(-30);
            var abandonedBeforeFanOut = utcNow.AddMinutes(-1);
            claimed = await Entities.FromSqlInterpolated($"""
                SELECT * FROM notification
                WHERE (lifecycle_status = 'scheduled' AND scheduled_at <= {utcNow})
                   OR (lifecycle_status = 'processing' AND delivery_attempts < 3 AND
                       (processing_started_at < {staleBefore}
                        OR (processing_started_at < {abandonedBeforeFanOut}
                            AND NOT EXISTS (
                                SELECT 1 FROM notification_recipient recipient
                                WHERE recipient.notification_id = notification.notification_id))))
                ORDER BY scheduled_at, notification_id
                FOR UPDATE SKIP LOCKED
                LIMIT {batchSize}
                """).ToListAsync(cancellationToken);
            foreach (var notification in claimed)
            {
                notification.LifecycleStatus = "processing";
                notification.ProcessingStartedAt = utcNow;
                notification.DeliveryAttempts++;
                notification.FailureReason = null;
                notification.FailedAt = null;
            }
            if (claimed.Count > 0)
            {
                var claimedIds = claimed.Select(notification => notification.NotificationId).ToArray();
                await DbContext.NotificationRecipients
                    .Where(recipient => claimedIds.Contains(recipient.NotificationId))
                    .LoadAsync(cancellationToken);
                var creatorIds = claimed.Where(notification => notification.CreatedByStaffId.HasValue)
                    .Select(notification => notification.CreatedByStaffId!.Value).Distinct().ToArray();
                if (creatorIds.Length > 0)
                    await DbContext.Staff
                        .Where(staff => creatorIds.Contains(staff.StaffId))
                        .LoadAsync(cancellationToken);
            }
            await DbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        return claimed;
    }

    public async Task<IReadOnlyList<string>> GetActivePushTokensAsync(
        IReadOnlyCollection<Guid> appUserIds, CancellationToken cancellationToken = default)
    {
        if (appUserIds.Count == 0) return [];
        var now = DateTime.UtcNow;
        return await DbContext.LoginDevices.AsNoTracking()
            .Where(device => device.AppUserId != null && appUserIds.Contains(device.AppUserId.Value) &&
                device.RevokedAt == null && device.ExpiresAt > now && device.PushToken != null)
            .Select(device => device.PushToken!)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
