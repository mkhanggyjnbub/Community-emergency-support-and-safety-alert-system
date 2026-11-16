using Microsoft.EntityFrameworkCore;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.BLL.DTOs.Notifications;

namespace SOS.API.Hubs;

// Keep invalidations pending until the surrounding report transaction commits.
public sealed class ReportChangeBuffer(IReportRealtimePublisher publisher,
    INotificationRealtimePublisher? notifications = null, ILogger<ReportChangeBuffer>? logger = null)
{
    private bool saving, pending;
    private readonly Dictionary<Guid, Notification> savingNotifications = [];
    private readonly Dictionary<Guid, Notification> pendingNotifications = [];
    public void Capture(DbContext context)
    {
        context.ChangeTracker.DetectChanges();
        savingNotifications.Clear();
        foreach (var entry in context.ChangeTracker.Entries<Notification>().Where(e =>
            e.State == EntityState.Added && e.Entity.NotificationType == "report_penalty"))
            savingNotifications[entry.Entity.NotificationId] = entry.Entity;
        saving = context.ChangeTracker.Entries<Report>().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);
    }
    public async Task SavedAsync(bool hasTransaction)
    {
        pending |= saving; saving = false;
        foreach (var item in savingNotifications) pendingNotifications[item.Key] = item.Value;
        savingNotifications.Clear();
        if (!hasTransaction) await CommittedAsync();
    }
    public void SaveFailed() { saving = false; savingNotifications.Clear(); }
    public void RolledBack() { saving = false; pending = false; savingNotifications.Clear(); pendingNotifications.Clear(); }
    public async Task CommittedAsync()
    {
        var changed = pending; pending = false;
        if (changed) await publisher.PublishChangedAsync();
        var deliveries = pendingNotifications.Values.ToArray(); pendingNotifications.Clear();
        if (notifications is null) return;
        foreach (var notification in deliveries)
        foreach (var recipient in notification.NotificationRecipients)
        {
            if (recipient.AppUserId is not Guid userId) continue;
            try
            {
                await notifications.PublishToUserAsync(userId, new NotificationResponse {
                    NotificationId = notification.NotificationId, NotificationType = notification.NotificationType,
                    Title = notification.Title, Summary = notification.Content, CreatedAt = notification.CreatedAt,
                    ReceivedAt = notification.CreatedAt, IsRead = false,
                    SenderName = notification.CreatedByStaff?.FullName ?? "System",
                    SenderRole = notification.CreatedByStaff?.Position ?? "System"
                });
            }
            catch (Exception) { logger?.LogWarning("Report notification was saved but realtime delivery failed."); }
        }
    }
}
