using SOS.DAL.Repositories.Models;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
namespace SOS.DAL.Repositories.Implementations;
public sealed class SupporterCoordinationRepository(SosDbContext db) : ISupporterCoordinationRepository
{
    public async Task<(IReadOnlyList<AppUser> Items, int Total)> ListAsync(string search, string? status, bool? available, int page, int size, CancellationToken ct)
    {
        var q = db.AppUsers.AsNoTracking().Where(u => u.UserType == "Supporter" && u.Status != "deleted");
        if (search.Length > 0) q = q.Where(u => u.FullName.ToLower().Contains(search) || u.Email.ToLower().Contains(search));
        if (status != null) q = q.Where(u => u.SupporterStatus == status);
        if (available.HasValue) q = q.Where(u => u.IsAvailableForSupport == available.Value);
        var total = await q.CountAsync(ct);
        return (await q.OrderBy(u => u.FullName).ThenBy(u => u.AppUserId).Skip((page-1)*size).Take(size).ToListAsync(ct), total);
    }
    public async Task<IReadOnlyList<AppUser>> CandidatesAsync(DateTime freshSince, CancellationToken ct) =>
        await CandidatesQuery(freshSince).ToListAsync(ct);
    private IQueryable<AppUser> CandidatesQuery(DateTime freshSince)
    {
        var busy = db.RescueRequests.Where(RescueCoordinationRules.Busy(DateTime.UtcNow));
        return db.AppUsers.AsNoTracking().Where(u => u.UserType == "Supporter" && u.Status == "active" && u.SupporterStatus == "active"
            && u.IsAvailableForSupport && u.SupportLocation != null && u.SupportLocationCapturedAt >= freshSince
            && !busy.Any(a => a.SupporterUserId == u.AppUserId));
    }
    public Task<bool> BusyAsync(Guid supporter, Guid? exceptSos, CancellationToken ct) =>
        db.RescueRequests.Where(RescueCoordinationRules.Busy(DateTime.UtcNow)).AnyAsync(a => a.SupporterUserId == supporter
            && (!exceptSos.HasValue || a.SosRequestId != exceptSos.Value), ct);
    public async Task LockSupporterAsync(Guid id, CancellationToken ct)
    {
        // Serialize eligibility checks with credibility updates that lock the same account row.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM public.app_user WHERE app_user_id = {id} FOR UPDATE", ct);
        var tracked = db.ChangeTracker.Entries<AppUser>().FirstOrDefault(e => e.Entity.AppUserId == id);
        if (tracked != null) await tracked.ReloadAsync(ct);
    }
    public async Task LockSosAsync(Guid id, CancellationToken ct)
    {
        // Coordinate with ordinary SOS updates too: do not reopen a concurrently closed SOS.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM public.sos_request WHERE sos_request_id = {id} FOR UPDATE", ct);
        var tracked = db.ChangeTracker.Entries<SosRequest>().FirstOrDefault(e => e.Entity.SosRequestId == id);
        if (tracked != null) await tracked.ReloadAsync(ct);
    }
    public async Task ExpirePendingAsync(Guid supporter, DateTime now, CancellationToken ct)
    {
        // Called under the shared supporter lock before allocating another assignment.
        var expired = await db.RescueRequests.Where(a => a.SupporterUserId == supporter && a.Status == "pending"
            && (a.SosRequest.Status != "pending" && a.SosRequest.Status != "active"
                || a.AdditionalRescueRequestId != null && (a.AdditionalRescueRequest!.Status != "active"
                    || a.AdditionalRescueRequest.ExpiresAt <= now
                    || a.AdditionalRescueRequest.AcceptedSupporterCount >= a.AdditionalRescueRequest.RequestedSupporterCount)))
            .ToListAsync(ct);
        foreach (var row in expired) {
            row.Status = "cancelled";
            row.CancelReason = "Dispatcher invitation expired or SOS ended.";
            row.CancelledAt = now;
        }
        // Release unique pending-assignment constraints before a new INSERT in the same transaction.
        if (expired.Count > 0) await db.SaveChangesAsync(ct);
    }
    // Tracked reads are performed again inside the unit-of-work transaction before writes.
    public Task<SosRequest?> SosAsync(Guid id, CancellationToken ct) => db.SosRequests.Include(s => s.RequesterUser).FirstOrDefaultAsync(s => s.SosRequestId == id, ct);
    public async Task<IReadOnlyList<SosRequest>> ActiveSosAsync(CancellationToken ct) => await db.SosRequests.AsNoTracking().Include(s => s.RequesterUser).Where(s => s.Status == "pending" || s.Status == "active").OrderByDescending(s => s.TriggeredAt).Take(200).ToListAsync(ct);
    public Task<RescueRequest?> FindAsync(Guid id, CancellationToken ct) => db.RescueRequests.Include(a => a.AdditionalRescueRequest).Include(a => a.SosRequest).ThenInclude(s => s.RequesterUser).Include(a => a.SupporterUser).FirstOrDefaultAsync(a => a.RescueRequestId == id, ct);
    public Task<RescueRequest?> ExistingAsync(Guid sos, Guid supporter, CancellationToken ct) => db.RescueRequests.Include(a => a.AdditionalRescueRequest).FirstOrDefaultAsync(a => a.SosRequestId == sos && a.SupporterUserId == supporter && (a.Status == "pending" || a.Status == "accepted" || a.Status == "en_route" || a.Status == "arrived" || a.Status == "reserved" || a.Status == "pending_review"), ct);
    public async Task<IReadOnlyList<RescueRequest>> AssignmentsAsync(Guid? sos, Guid? owner, CancellationToken ct)
    {
        var q = db.RescueRequests.AsNoTracking().Include(a => a.AdditionalRescueRequest).Include(a => a.SupporterUser).Include(a => a.SosRequest).ThenInclude(s => s.RequesterUser).Where(a => a.DispatcherStaffId != null);
        if (sos.HasValue) q = q.Where(a => a.SosRequestId == sos.Value);
        if (owner.HasValue) q = q.Where(a => a.SupporterUserId == owner.Value && a.Status == "pending" && (a.SosRequest.Status == "pending" || a.SosRequest.Status == "active") && (a.AdditionalRescueRequestId == null || (a.AdditionalRescueRequest!.Status == "active" && a.AdditionalRescueRequest.ExpiresAt > DateTime.UtcNow && a.AdditionalRescueRequest.AcceptedSupporterCount < a.AdditionalRescueRequest.RequestedSupporterCount)));
        return await q.OrderByDescending(a => a.AssignedAt).Take(200).ToListAsync(ct);
    }
    public Notification Add(RescueRequest row)
    {
        db.RescueRequests.Add(row);
        var notification = new Notification {
            NotificationId = Guid.CreateVersion7(), CreatedByStaffId = row.DispatcherStaffId,
            NotificationType = "support_assignment", Title = "New support request",
            Content = "A Dispatcher has requested your help. Open Rescue to accept or decline.",
            TargetType = "sos_request", TargetId = row.SosRequestId, CreatedAt = row.AssignedAt,
            NotificationRecipients = [new NotificationRecipient { RecipientId = Guid.CreateVersion7(), AppUserId = row.SupporterUserId, DeliveryStatus = "pending", IsHidden = false }]
        };
        db.Notifications.Add(notification);
        return notification;
    }
}
