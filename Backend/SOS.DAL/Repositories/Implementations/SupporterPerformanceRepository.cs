using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SupporterPerformanceRepository(SosDbContext db) : ISupporterPerformanceRepository
{
    public Task<AppUser?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.AppUsers.AsNoTracking()
            .Include(user => user.SupporterPerformance)
            .FirstOrDefaultAsync(user => user.AppUserId == userId, cancellationToken);

    public async Task<(int Assigned, int Completed, int Cancelled, int Declined, decimal? AverageResponseSeconds)> GetTaskMetricsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var tasks = db.RescueRequests.AsNoTracking().Where(task => task.SupporterUserId == userId);
        var assigned = await tasks.CountAsync(cancellationToken);
        var completed = await tasks.CountAsync(task => task.Status == "completed", cancellationToken);
        var cancelled = await tasks.CountAsync(task => task.Status == "cancelled", cancellationToken);
        var declined = await tasks.CountAsync(task => task.Status == "declined", cancellationToken);
        var responseTimes = await tasks
            .Where(task => task.RespondedAt.HasValue)
            .Select(task => new { task.AssignedAt, task.RespondedAt })
            .ToListAsync(cancellationToken);
        decimal? average = responseTimes.Count == 0
            ? null
            : (decimal)responseTimes.Average(item =>
                (item.RespondedAt!.Value - item.AssignedAt).TotalSeconds);
        return (assigned, completed, cancelled, declined, average);
    }

    public async Task<(List<SupportPointHistory> Items, int TotalCount)> GetHistoryAsync(
        Guid userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = db.SupportPointHistories.AsNoTracking()
            .Where(history => history.SupporterUserId == userId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Include(history => history.PointRestoreRequests)
            .OrderByDescending(history => history.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<SupportPointHistory?> GetHistoryByIdAsync(Guid historyId, CancellationToken cancellationToken = default) =>
        db.SupportPointHistories.AsNoTracking()
            .Include(history => history.PointRestoreRequests)
            .FirstOrDefaultAsync(history => history.SupportPointHistoryId == historyId, cancellationToken);

    public async Task<SupportPointHistory> UpdatePointsAsync(
        Guid targetUserId,
        Guid administratorId,
        int pointDelta,
        string reason,
        string idempotencyKey,
        DateTime changedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (await db.SupportPointHistories.AnyAsync(item => item.IdempotencyKey == idempotencyKey, cancellationToken))
                throw new InvalidOperationException("This support point update has already been processed.");

            var user = await db.AppUsers.Include(item => item.SupporterPerformance)
                .FirstOrDefaultAsync(item => item.AppUserId == targetUserId, cancellationToken)
                ?? throw new KeyNotFoundException($"User with ID '{targetUserId}' was not found.");
            if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Support points can only be updated for Supporter accounts.");

            user.SupporterPerformance ??= new SupporterPerformance
            {
                SupporterUserId = targetUserId,
                UpdatedAt = changedAt
            };
            var oldBalance = user.SupporterPerformance.CurrentSupportPoints;
            var newBalance = Math.Max(0, oldBalance + pointDelta);
            var appliedDelta = newBalance - oldBalance;
            if (appliedDelta == 0)
                throw new InvalidOperationException("The update does not change the current support point balance.");

            user.SupporterPerformance.CurrentSupportPoints = newBalance;
            user.SupporterPerformance.UpdatedAt = changedAt;
            var history = new SupportPointHistory
            {
                SupportPointHistoryId = Guid.NewGuid(),
                SupporterUserId = targetUserId,
                PointDelta = appliedDelta,
                BalanceAfter = newBalance,
                EventType = "adjustment",
                Reason = reason,
                ApprovedByStaffId = administratorId,
                IdempotencyKey = idempotencyKey,
                CreatedAt = changedAt
            };
            await db.SupportPointHistories.AddAsync(history, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return history;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<bool> HasPendingRestoreRequestAsync(Guid requesterUserId, Guid historyId, CancellationToken cancellationToken = default) =>
        db.PointRestoreRequests.AsNoTracking().AnyAsync(
            request => request.RequesterUserId == requesterUserId &&
                       request.SupportPointHistoryId == historyId &&
                       request.Status == "pending",
            cancellationToken);

    public async Task<PointRestoreRequest> AddRestoreRequestAsync(PointRestoreRequest request, CancellationToken cancellationToken = default)
    {
        await db.PointRestoreRequests.AddAsync(request, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return request;
        }
        catch (DbUpdateException)
        {
            db.Entry(request).State = EntityState.Detached;
            if (request.SupportPointHistoryId.HasValue &&
                await HasPendingRestoreRequestAsync(request.RequesterUserId, request.SupportPointHistoryId.Value, cancellationToken))
                throw new InvalidOperationException("A restore request for this deduction is already pending.");
            throw;
        }
    }
}
