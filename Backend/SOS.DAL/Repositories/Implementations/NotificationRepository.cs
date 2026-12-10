using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.DAL.Repositories.Implementations;

public sealed class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public Task<CredibilityHistory?> GetPenaltyHistoryAsync(Guid violationId, Guid userId, CancellationToken cancellationToken = default) =>
        DbContext.CredibilityHistories.AsNoTracking().Include(h => h.PointRestoreRequests)
            .FirstOrDefaultAsync(h => h.UserId == userId && h.ViolationRecordId == violationId && h.PointDelta < 0, cancellationToken);

    public Task<CredibilityHistory?> GetCredibilityDeductionAsync(Guid historyId, Guid userId, CancellationToken cancellationToken = default) =>
        DbContext.CredibilityHistories.AsNoTracking().Include(h => h.PointRestoreRequests)
            .FirstOrDefaultAsync(h => h.UserId == userId && h.HistoryId == historyId && h.PointDelta < 0, cancellationToken);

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

    public async Task<IReadOnlyList<Guid>> GetAppUserRecipientIdsAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default) =>
        await DbContext.NotificationRecipients
            .AsNoTracking()
            .Where(recipient => recipient.NotificationId == notificationId &&
                recipient.AppUserId.HasValue)
            .Select(recipient => recipient.AppUserId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<NotificationRecipient> Items, int TotalCount)> SearchReceivedNotificationsAsync(
        Guid staffId, ReceivedNotificationFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = DbContext.NotificationRecipients
            .AsNoTracking()
            .Where(recipient => !recipient.IsHidden &&
                recipient.StaffId == staffId &&
                recipient.Notification.LifecycleStatus == "sent" &&
                !(recipient.Notification.CreatedByStaffId == staffId &&
                  (recipient.Notification.NotificationType == "normal" ||
                   recipient.Notification.NotificationType == "emergency")));

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var pattern = $"%{filter.SearchTerm}%";
            query = query.Where(recipient =>
                EF.Functions.ILike(recipient.Notification.Title, pattern) ||
                EF.Functions.ILike(recipient.Notification.Content, pattern));
        }
        if (filter.IsRead.HasValue)
            query = filter.IsRead.Value
                ? query.Where(recipient => recipient.ReadAt != null)
                : query.Where(recipient => recipient.ReadAt == null);
        if (filter.FromDate.HasValue)
            query = query.Where(recipient =>
                (recipient.DeliveredAt ?? recipient.Notification.SentAt ?? recipient.Notification.CreatedAt) >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            query = query.Where(recipient =>
                (recipient.DeliveredAt ?? recipient.Notification.SentAt ?? recipient.Notification.CreatedAt) <= filter.ToDate.Value);
        if (!string.IsNullOrWhiteSpace(filter.SenderActor))
        {
            var senderActor = filter.SenderActor;
            query = senderActor == "system"
                ? query.Where(recipient => recipient.Notification.CreatedByStaffId == null &&
                    recipient.Notification.CreatedByAppUserId == null)
                : query.Where(recipient =>
                    (recipient.Notification.CreatedByStaff != null &&
                     recipient.Notification.CreatedByStaff.Position.ToLower() == senderActor) ||
                    (recipient.Notification.CreatedByAppUser != null &&
                     recipient.Notification.CreatedByAppUser.UserType.ToLower() == senderActor));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(recipient => recipient.Notification)
                .ThenInclude(notification => notification.CreatedByStaff)
            .Include(recipient => recipient.Notification)
                .ThenInclude(notification => notification.CreatedByAppUser)
            .OrderByDescending(recipient =>
                recipient.DeliveredAt ?? recipient.Notification.SentAt ?? recipient.Notification.CreatedAt)
            .ThenByDescending(recipient => recipient.NotificationId)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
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

    public async Task<(IReadOnlyList<Notification> Items, int TotalCount)> SearchCreatedNotificationsAsync(
        Guid staffId, CreatedNotificationFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = Entities.AsNoTracking()
            .Where(notification => notification.CreatedByStaffId == staffId &&
                !notification.IsHiddenByCreator &&
                (notification.NotificationType == "normal" || notification.NotificationType == "emergency"));

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var pattern = $"%{filter.SearchTerm}%";
            query = query.Where(notification =>
                EF.Functions.ILike(notification.Title, pattern) ||
                EF.Functions.ILike(notification.Content, pattern));
        }
        if (filter.IsScheduled.HasValue)
            query = filter.IsScheduled.Value
                ? query.Where(notification => notification.ScheduledAt != null)
                : query.Where(notification => notification.ScheduledAt == null);
        if (!string.IsNullOrWhiteSpace(filter.LifecycleStatus))
            query = query.Where(notification => notification.LifecycleStatus == filter.LifecycleStatus);
        if (filter.FromDate.HasValue)
            query = ApplyCreatedDateFrom(query, filter.DateType, filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            query = ApplyCreatedDateTo(query, filter.DateType, filter.ToDate.Value);
        if (!string.IsNullOrWhiteSpace(filter.RecipientActor))
        {
            var recipientActor = filter.RecipientActor;
            query = recipientActor is "customer" or "supporter"
                ? query.Where(notification => notification.NotificationRecipients.Any(recipient =>
                    recipient.AppUser != null && recipient.AppUser.UserType.ToLower() == recipientActor))
                : query.Where(notification => notification.NotificationRecipients.Any(recipient =>
                    recipient.Staff != null && recipient.Staff.Position.ToLower() == recipientActor));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(notification => notification.NotificationRecipients)
            .Include(notification => notification.CreatedByStaff)
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.NotificationId)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    private static IQueryable<Notification> ApplyCreatedDateFrom(
        IQueryable<Notification> query, string dateType, DateTime value) => dateType switch
        {
            "scheduled" => query.Where(notification => notification.ScheduledAt >= value),
            "sent" => query.Where(notification => notification.SentAt >= value),
            _ => query.Where(notification => notification.CreatedAt >= value)
        };

    private static IQueryable<Notification> ApplyCreatedDateTo(
        IQueryable<Notification> query, string dateType, DateTime value) => dateType switch
        {
            "scheduled" => query.Where(notification => notification.ScheduledAt <= value),
            "sent" => query.Where(notification => notification.SentAt <= value),
            _ => query.Where(notification => notification.CreatedAt <= value)
        };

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

    public Task<int> DeleteCreatedNotificationAsync(
        Guid notificationId, Guid staffId,
        CancellationToken cancellationToken = default) =>
        Entities
            .Where(notification =>
                notification.NotificationId == notificationId &&
                notification.CreatedByStaffId == staffId &&
                !notification.IsHiddenByCreator &&
                (notification.NotificationType == NotificationConstants.NormalType ||
                 notification.NotificationType == NotificationConstants.EmergencyType) &&
                notification.LifecycleStatus != NotificationConstants.ProcessingStatus)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(notification => notification.IsHiddenByCreator, true),
                cancellationToken);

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
            // A hidden scheduled notification was cancelled by its creator.
            var staleBefore = utcNow.AddMinutes(-30);
            var abandonedBeforeFanOut = utcNow.AddMinutes(-1);
            claimed = await Entities.FromSqlInterpolated($"""
                SELECT notification.*, notification.xmin FROM notification
                WHERE (
                    (lifecycle_status = 'scheduled' AND is_hidden_by_creator = false AND scheduled_at <= {utcNow})
                    OR (lifecycle_status = 'processing' AND delivery_attempts < 3 AND
                       is_hidden_by_creator = false AND
                       (processing_started_at < {staleBefore}
                        OR (processing_started_at < {abandonedBeforeFanOut}
                            AND NOT EXISTS (
                                SELECT 1 FROM notification_recipient recipient
                                WHERE recipient.notification_id = notification.notification_id)))))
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

    public async Task<IReadOnlyList<Guid>> GetUsersWithActivePushTokensAsync(
        IReadOnlyCollection<Guid> appUserIds, CancellationToken cancellationToken = default)
    {
        if (appUserIds.Count == 0) return [];
        var now = DateTime.UtcNow;
        return await DbContext.LoginDevices.AsNoTracking()
            .Where(device => device.AppUserId != null && appUserIds.Contains(device.AppUserId.Value) &&
                device.RevokedAt == null && device.ExpiresAt > now && device.PushToken != null)
            .Select(device => device.AppUserId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
    }
}
