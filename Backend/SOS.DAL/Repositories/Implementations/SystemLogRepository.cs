using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Implementations;
public sealed class SystemLogRepository(SosDbContext db) : ISystemLogRepository
{
    public async Task<(IReadOnlyList<SystemActivityLog> Items, int Total)> ListAsync(DateTime from, DateTime to, string? type, string? result, string search, int page, int size, CancellationToken ct)
    {
        var q = db.SystemActivityLogs.AsNoTracking().Where(l => l.CreatedAt >= from && l.CreatedAt < to);
        if (type != null) q = q.Where(l => l.EntityType == type);
        if (result != null) q = q.Where(l => l.Result == result);
        if (search.Length > 0) {
            Guid.TryParse(search, out var id);
            q = q.Where(l => l.ActionCode.ToLower().Contains(search) || l.ActorAppUser != null && l.ActorAppUser.FullName.ToLower().Contains(search) || l.ActorStaff != null && l.ActorStaff.FullName.ToLower().Contains(search) || id != Guid.Empty && (l.EntityId == id || l.RequestId == id));
        }
        var total = await q.CountAsync(ct);
        var items = await q.Include(l => l.ActorAppUser).Include(l => l.ActorStaff).OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.ActivityLogId).Skip((page-1)*size).Take(size).ToListAsync(ct);
        return (items,total);
    }
    public async Task RecordRequestAsync(ActivityRequestData request, CancellationToken ct)
    {
        // A successful persisted business event already describes this request. Retries without a change
        // get a REQUEST event instead, never another SOS_CREATED / *_CREATED event.
        if (request.StatusCode < 400 && await db.SystemActivityLogs.AnyAsync(l => l.CreatedAt >= DateTime.UtcNow.AddMinutes(-10) && l.RequestId == request.RequestId && l.Result == "success", ct)) return;
        db.SystemActivityLogs.Add(new SystemActivityLog {
            ActivityLogId = Guid.CreateVersion7(), ActorAppUserId = request.AppUserId, ActorStaffId = request.StaffId,
            RequestId = request.RequestId, ActionCode = request.ActionCode, EntityType = request.EntityType, EntityId = request.EntityId,
            Result = request.StatusCode is 401 or 403 ? "denied" : request.StatusCode >= 400 ? "failure" : "success", CreatedAt = DateTime.UtcNow,
            Metadata = JsonSerializer.Serialize(new { source = "request", statusCode = request.StatusCode, method = request.Method })
        });
        await db.SaveChangesAsync(ct);
    }
}
