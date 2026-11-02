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

    public async Task<IReadOnlyList<Notification>> GetCreatedNotificationsAsync(
        Guid staffId, CancellationToken cancellationToken = default) =>
        await Entities.AsNoTracking()
            .Include(notification => notification.NotificationRecipients)
            .Where(notification => notification.CreatedByStaffId == staffId &&
                (notification.NotificationType == "normal" || notification.NotificationType == "emergency"))
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.NotificationId)
            .ToListAsync(cancellationToken);

    public Task<Notification?> GetCreatedNotificationAsync(
        Guid notificationId, Guid staffId, bool tracking,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Notification> query = Entities.Include(notification => notification.NotificationRecipients);
        if (!tracking) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(notification =>
            notification.NotificationId == notificationId && notification.CreatedByStaffId == staffId &&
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
        var locationFiltered = !string.IsNullOrWhiteSpace(provinceCode) && !string.IsNullOrWhiteSpace(communeCode);

        IReadOnlyList<Guid> appUserIds = [];
        if (includeCustomers || includeSupporters)
        {
            var users = DbContext.AppUsers.AsNoTracking().Where(user =>
                user.Status == "active" &&
                ((includeCustomers && user.UserType == "Customer") ||
                 (includeSupporters && user.UserType == "Supporter" && user.SupporterStatus == "active")));
            if (locationFiltered)
            {
                users = users.Where(user =>
                    (user.ProvinceCode == provinceCode && user.CommuneCode == communeCode) ||
                    (user.ProvinceCode == null && user.CommuneCode == null && user.Address == canonicalAddress));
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
        await using var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);
        // A worker owns a processing row for up to 30 minutes. This avoids a second
        // worker replaying a large fan-out while still recovering abandoned work.
        var staleBefore = utcNow.AddMinutes(-30);
        var claimed = await Entities.FromSqlInterpolated($"""
            SELECT * FROM notification
            WHERE (lifecycle_status = 'scheduled' AND scheduled_at <= {utcNow})
               OR (lifecycle_status = 'processing' AND processing_started_at < {staleBefore})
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
        await DbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (claimed.Count > 0)
        {
            var claimedIds = claimed.Select(notification => notification.NotificationId).ToArray();
            await DbContext.NotificationRecipients
                .Where(recipient => claimedIds.Contains(recipient.NotificationId))
                .LoadAsync(cancellationToken);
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
