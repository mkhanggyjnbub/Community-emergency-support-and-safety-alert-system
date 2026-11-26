using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SupporterPerformanceRepository(SosDbContext db) : ISupporterPerformanceRepository
{
    public async Task InitializePointsIfMissingAsync(Guid userId, int initialPoints, DateTime changedAt,
        CancellationToken cancellationToken)
    {
        // Match the trigger's lock order and persist both rows before EF saves the role change.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM public.app_user WHERE app_user_id = {userId} FOR UPDATE", cancellationToken);
        var key = $"supporter-initial:{userId:N}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH initialized AS (
                INSERT INTO public.supporter_performance (supporter_user_id, current_support_points, updated_at)
                VALUES ({userId}, {initialPoints}, {changedAt})
                ON CONFLICT (supporter_user_id) DO NOTHING
                RETURNING supporter_user_id, current_support_points
            )
            INSERT INTO public.support_point_history
                (supporter_user_id, point_delta, balance_after, event_type, reason, idempotency_key, created_at)
            SELECT supporter_user_id, current_support_points, current_support_points,
                {SupportPointEventTypes.AccountInitialization}, 'Initial points on becoming a Supporter', {key}, {changedAt}
            FROM initialized
            """, cancellationToken);
    }

    public Task<int> ExpirePointSuspensionsAsync(DateTime now, CancellationToken cancellationToken) =>
        db.AppUsers.Where(user => user.UserType == "Supporter" && user.SupporterStatus == "suspended"
                && user.SupporterSuspendedUntil <= now)
            .ExecuteUpdateAsync(update => update
                .SetProperty(user => user.SupporterStatus, "active")
                .SetProperty(user => user.SupporterSuspendedUntil, (DateTime?)null)
                .SetProperty(user => user.UpdatedAt, now), cancellationToken);

    public Task<AppUser?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.AppUsers.AsNoTracking()
            .Include(user => user.SupporterPerformance)
            .FirstOrDefaultAsync(user => user.AppUserId == userId, cancellationToken);

    public Task<bool> HasCustomerSupportRelationshipAsync(
        Guid customerUserId,
        Guid supporterUserId,
        CancellationToken cancellationToken = default) =>
        db.RescueRequests.AsNoTracking().AnyAsync(
            rescue => rescue.SupporterUserId == supporterUserId &&
                      rescue.SosRequest.RequesterUserId == customerUserId &&
                      rescue.Status != "pending" &&
                      rescue.Status != "declined",
            cancellationToken);

    public async Task<(int Assigned, int Completed, int Cancelled, int Declined, decimal? AverageResponseSeconds)> GetTaskMetricsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var tasks = db.RescueRequests.AsNoTracking().Where(task => task.SupporterUserId == userId);
        var assigned = await tasks.CountAsync(cancellationToken);
        var completed = await tasks.CountAsync(task => task.Status == "completed", cancellationToken);
        var cancelled = await tasks.CountAsync(task => task.Status == "cancelled", cancellationToken);
        var declined = await tasks.CountAsync(task => task.Status == "declined", cancellationToken);
        // A decline is a decision, not a rescue response. Only accepted/progressed
        // assignments with a valid timestamp contribute to response performance.
        var responseTimes = await tasks
            .Where(task => task.RespondedAt.HasValue &&
                           task.RespondedAt >= task.AssignedAt &&
                           (task.Status == "accepted" ||
                            task.Status == "en_route" ||
                            task.Status == "arrived" ||
                            task.Status == "completed"))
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
            .Include(history => history.ViolationRecord).ThenInclude(record => record!.CredibilityHistories)
            .OrderByDescending(history => history.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<SupportPointHistory?> GetHistoryByIdAsync(Guid historyId, CancellationToken cancellationToken = default) =>
        db.SupportPointHistories.AsNoTracking()
            .Include(history => history.PointRestoreRequests)
            .Include(history => history.ViolationRecord).ThenInclude(record => record!.SourceReport)
            .Include(history => history.ViolationRecord).ThenInclude(record => record!.CredibilityHistories)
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
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({targetUserId.ToString()}, 0))",
                cancellationToken);
            if (await db.SupportPointHistories.AnyAsync(item => item.IdempotencyKey == idempotencyKey, cancellationToken))
                throw new InvalidOperationException("This support point update has already been processed.");

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM app_user WHERE app_user_id = {targetUserId} FOR UPDATE", cancellationToken);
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
            var change = SupportPointPolicy.Apply(oldBalance, pointDelta);
            var newBalance = change.NewBalance;
            var appliedDelta = change.AppliedDelta;
            if (appliedDelta == 0)
                throw new InvalidOperationException("The update does not change the current support point balance.");

            user.SupporterPerformance.CurrentSupportPoints = newBalance;
            user.SupporterPerformance.UpdatedAt = changedAt;
            if (appliedDelta < 0) SupporterPointSuspension.ApplyAfterDeduction(user, newBalance, changedAt);
            var history = new SupportPointHistory
            {
                SupportPointHistoryId = Guid.NewGuid(),
                SupporterUserId = targetUserId,
                PointDelta = appliedDelta,
                BalanceAfter = newBalance,
                EventType = SupportPointEventTypes.ManualAdjustment,
                Reason = reason,
                PerformedByStaffId = administratorId,
                IdempotencyKey = idempotencyKey,
                CreatedAt = changedAt
            };
            await db.SupportPointHistories.AddAsync(history, cancellationToken);
            await SupporterLifecyclePersistence.ApplyPointThresholdAsync(
                db, user, user.SupporterPerformance, reason, idempotencyKey, changedAt,
                history.SupportPointHistoryId, null, administratorId, cancellationToken);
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

    public async Task<(List<PointRestoreRequest> Items, int TotalCount)> GetPagedRestoreRequestsAsync(
        Guid? requesterUserId,
        string? status,
        int pageNumber,
        int pageSize,
        string staffRole,
        CancellationToken cancellationToken = default)
    {
        var query = RestoreRequestQueries.ForStaff(db, staffRole)
            .Where(request => request.SupportPointHistoryId != null)
            .Include(request => request.RequesterUser)
            .Include(request => request.SupportPointHistory).ThenInclude(history => history!.ViolationRecord)
            .AsQueryable();

        if (requesterUserId.HasValue)
            query = query.Where(request => request.RequesterUserId == requesterUserId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(request => request.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.RestoreRequestId)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public Task<PointRestoreRequest?> GetRestoreRequestByIdAsync(
        Guid restoreRequestId,
        string staffRole,
        CancellationToken cancellationToken = default) =>
        RestoreRequestQueries.ForStaff(db, staffRole)
            .Include(request => request.RequesterUser)
            .Include(request => request.SupportPointHistory).ThenInclude(history => history!.ViolationRecord)
            .FirstOrDefaultAsync(
                request => request.RestoreRequestId == restoreRequestId &&
                           request.SupportPointHistoryId != null,
                cancellationToken);

    public async Task<PointRestoreRequest> ReviewRestoreRequestAsync(
        Guid restoreRequestId,
        Guid reviewerStaffId,
        string staffRole,
        string decision,
        int? restoredPoints,
        string reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var request = await db.PointRestoreRequests
                .FromSqlInterpolated(
                    $"SELECT * FROM point_restore_request WHERE restore_request_id = {restoreRequestId} AND support_point_history_id IS NOT NULL FOR UPDATE")
                .Include(item => item.RequesterUser)
                .Include(item => item.SupportPointHistory).ThenInclude(history => history!.ViolationRecord)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException(
                    $"Support Point restore request with ID '{restoreRequestId}' was not found.");

            if (!await RestoreRequestQueries.ForStaff(db, staffRole)
                .AnyAsync(item => item.RestoreRequestId == restoreRequestId, cancellationToken))
            {
                throw new KeyNotFoundException($"Support Point restore request with ID '{restoreRequestId}' was not found.");
            }

            if (!string.Equals(request.Status, "pending", StringComparison.OrdinalIgnoreCase) ||
                request.ReviewedByStaffId.HasValue ||
                request.ReviewedAt.HasValue)
            {
                throw new InvalidOperationException("This restore request has already been reviewed.");
            }
            if (decision is not ("approved" or "rejected"))
            {
                throw new ArgumentException(
                    "Decision must be approved or rejected.",
                    nameof(decision));
            }
            var requesterIsSupporter = string.Equals(
                request.RequesterUser.UserType, "Supporter", StringComparison.OrdinalIgnoreCase);
            var requesterIsDemoted = string.Equals(
                request.RequesterUser.UserType, "Customer", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(request.RequesterUser.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase);
            if (!requesterIsSupporter && !requesterIsDemoted)
            {
                throw new InvalidOperationException(
                    "Support Point restoration is only available for Supporters or demoted former Supporters.");
            }

            var sourceHistory = request.SupportPointHistory
                ?? throw new InvalidOperationException(
                    "The restore request is missing its Support Point history entry.");
            if (sourceHistory.SupporterUserId != request.RequesterUserId)
            {
                throw new InvalidOperationException(
                    "The restore request does not belong to the Supporter who owns the deduction.");
            }
            if (sourceHistory.PointDelta >= 0)
            {
                throw new InvalidOperationException("Only a Support Point deduction can be restored.");
            }

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({sourceHistory.SupportPointHistoryId.ToString()}, 0))",
                cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({request.RequesterUserId.ToString()}, 0))",
                cancellationToken);

            if (string.Equals(decision, "approved", StringComparison.Ordinal))
            {
                var originallyDeducted = sourceHistory.PointDelta == int.MinValue
                    ? int.MaxValue
                    : Math.Abs(sourceHistory.PointDelta);
                var previouslyRestored = await db.PointRestoreRequests
                    .Where(item => item.SupportPointHistoryId == sourceHistory.SupportPointHistoryId &&
                                   item.RestoreRequestId != restoreRequestId &&
                                   item.Status == "approved")
                    .SumAsync(item => item.RestoredPoints ?? 0, cancellationToken);
                var remainingRestorable = Math.Max(0, originallyDeducted - previouslyRestored);
                if (remainingRestorable == 0)
                {
                    throw new InvalidOperationException(
                        "This Support Point deduction has already been fully restored.");
                }
                if (restoredPoints is null or < 1 || restoredPoints > remainingRestorable)
                {
                    throw new ArgumentException(
                        $"RestoredPoints must be between 1 and {remainingRestorable}.",
                        nameof(restoredPoints));
                }

                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT 1 FROM app_user WHERE app_user_id = {request.RequesterUserId} FOR UPDATE", cancellationToken);
                var performance = await db.SupporterPerformances
                    .FirstOrDefaultAsync(
                        item => item.SupporterUserId == request.RequesterUserId,
                        cancellationToken)
                    ?? throw new InvalidOperationException(
                        "The requester does not have a Supporter performance record.");

                var change = SupportPointPolicy.Apply(
                    performance.CurrentSupportPoints,
                    restoredPoints.Value);
                if (change.AppliedDelta == 0)
                {
                    throw new InvalidOperationException(
                        "This Supporter already has the maximum Support Point balance.");
                }
                performance.CurrentSupportPoints = change.NewBalance;
                performance.UpdatedAt = reviewedAt;
                var restorationHistory = new SupportPointHistory
                {
                    SupportPointHistoryId = Guid.NewGuid(),
                    SupporterUserId = request.RequesterUserId,
                    SourceRestoreRequestId = restoreRequestId,
                    PerformedByStaffId = reviewerStaffId,
                    PointDelta = change.AppliedDelta,
                    BalanceAfter = performance.CurrentSupportPoints,
                    EventType = SupportPointEventTypes.Restoration,
                    Reason = $"Support Points restored: {reviewNote}",
                    IdempotencyKey = $"support-point-restore:{restoreRequestId}",
                    CreatedAt = reviewedAt
                };
                await db.SupportPointHistories.AddAsync(restorationHistory, cancellationToken);
                restoredPoints = change.AppliedDelta;
                var requester = request.RequesterUser;
                await SupporterLifecyclePersistence.ApplyApprovedRestorationAsync(
                    db, requester, performance, sourceHistory.SupportPointHistoryId,
                    restorationHistory.SupportPointHistoryId, restoreRequestId,
                    $"Support Points restored: {reviewNote}", reviewedAt,
                    reviewerStaffId, cancellationToken);
                await SupporterLifecyclePersistence.ApplyPointThresholdAsync(
                    db, requester, performance, $"Support Points restored: {reviewNote}",
                    $"support-point-restore:{restoreRequestId}", reviewedAt,
                    restorationHistory.SupportPointHistoryId, null, reviewerStaffId,
                    cancellationToken);
            }
            else
            {
                restoredPoints = null;
            }

            request.Status = decision;
            request.RestoredPoints = restoredPoints;
            request.ReviewNote = reviewNote;
            request.ReviewedByStaffId = reviewerStaffId;
            request.ReviewedAt = reviewedAt;

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return request;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
