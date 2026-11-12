using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
namespace SOS.DAL.Database;
/// <summary>Business changes and their audit rows commit or roll back together.</summary>
public sealed class ActivityLogInterceptor(IActivityContextAccessor actor) : SaveChangesInterceptor
{
    private readonly List<SystemActivityLog> pending = [];
    internal void Capture(DbContext db)
    {
        db.ChangeTracker.DetectChanges();
        var context = actor.Current;
        var existing = db.ChangeTracker.Entries<SystemActivityLog>().Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
        foreach (var log in existing) log.RequestId ??= context.RequestId;
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray())
        {
            var target = entry.Entity switch {
                SosRequest x => ("sos_request", x.SosRequestId, "SOS"),
                RescueRequest x => ("rescue_request", x.RescueRequestId, "RESCUE"),
                Checkpoint x => ("checkpoint", x.CheckpointId, "CHECKPOINT"),
                DangerousRoute x => ("dangerous_route", x.RouteId, "ROUTE"),
                DangerZone x => ("danger_zone", x.ZoneId, "ZONE"),
                Comment x => ("comment", x.CommentId, "COMMENT"),
                _ => ((string?)null, Guid.Empty, "")
            };
            if (target.Item1 == null || target.Item2 == Guid.Empty) continue;
            // Preserve existing domain history (e.g. moderator comment deletion) without a second event.
            if (existing.Any(l => l.EntityType == target.Item1 && l.EntityId == target.Item2 && l.Result == "success")) continue;
            var fields = entry.Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name).Order().ToArray();
            if (entry.State == EntityState.Modified && fields.Length == 0) continue;
            var status = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "Status");
            var previousStatus = SafeStatus(status?.OriginalValue);
            var currentStatus = SafeStatus(status?.CurrentValue);
            var action = entry.State == EntityState.Added ? "CREATED" : entry.State == EntityState.Deleted ? "DELETED" : "UPDATED";
            if (entry.State == EntityState.Modified && status?.IsModified == true) action = currentStatus is "deleted" ? "DELETED" : currentStatus is "archived" ? "ARCHIVED" : "STATUS_CHANGED";
            var code = $"{target.Item3}_{action}";
            if (entry.Entity is RescueRequest rescue) {
                if (entry.State == EntityState.Added && rescue.Status == "pending" && rescue.DispatcherStaffId != null) code = "SUPPORT_ASSIGNMENT_REQUESTED";
                else if (entry.State == EntityState.Added || status?.IsModified == true) code = rescue.Status switch { "accepted" => "RESCUE_ACCEPTED", "declined" => "RESCUE_DECLINED", "cancelled" => "RESCUE_CANCELLED", "completed" => "RESCUE_COMPLETED", _ => code };
            }
            var row = new SystemActivityLog {
                ActivityLogId = Guid.CreateVersion7(), ActorAppUserId = context.AppUserId, ActorStaffId = context.StaffId,
                RequestId = context.RequestId, ActionCode = code, EntityType = target.Item1, EntityId = target.Item2,
                Result = "success", CreatedAt = DateTime.UtcNow,
                // Never include property values, comment text, SOS messages, coordinates, images or credentials.
                Metadata = JsonSerializer.Serialize(new { source = "persistence", fields, previousStatus, status = currentStatus })
            };
            db.Set<SystemActivityLog>().Add(row); pending.Add(row); existing.Add(row);
        }
    }
    private static string? SafeStatus(object? value) => value is string s && s is "pending" or "active" or "approved" or "rejected" or "published" or "deleted" or "archived" or "accepted" or "declined" or "en_route" or "arrived" or "completed" or "cancelled" or "resolved" or "valid" or "invalid" ? s : null;
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result) { if (data.Context != null) Capture(data.Context); return result; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default) { if (data.Context != null) Capture(data.Context); return ValueTask.FromResult(result); }
    public override int SavedChanges(SaveChangesCompletedEventData data, int result) { pending.Clear(); return result; }
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken ct = default) { pending.Clear(); return ValueTask.FromResult(result); }
    internal void Discard(DbContext? db) { if (db != null) foreach (var row in pending) db.Entry(row).State = EntityState.Detached; pending.Clear(); }
    public override void SaveChangesFailed(DbContextErrorEventData data) => Discard(data.Context);
    public override Task SaveChangesFailedAsync(DbContextErrorEventData data, CancellationToken ct = default) { Discard(data.Context); return Task.CompletedTask; }
    public override void SaveChangesCanceled(DbContextEventData data) => Discard(data.Context);
    public override Task SaveChangesCanceledAsync(DbContextEventData data, CancellationToken ct = default) { Discard(data.Context); return Task.CompletedTask; }
}
