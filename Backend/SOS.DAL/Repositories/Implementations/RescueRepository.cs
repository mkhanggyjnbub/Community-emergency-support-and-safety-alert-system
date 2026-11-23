using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class RescueRepository : GenericRepository<RescueRequest>, IRescueRepository
{

    public RescueRepository(SosDbContext dbContext)
        : base(dbContext)
    {
    }

    public async Task<IReadOnlyList<RescueRequest>> GetActiveBySosAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default) =>
        await Entities
            .Where(rescue => rescue.SosRequestId == sosRequestId &&
                (rescue.Status == "pending" || rescue.Status == "accepted" ||
                 rescue.Status == "en_route" || rescue.Status == "arrived" ||
                 rescue.Status == "reserved" || rescue.Status == "pending_review"))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetBusySupporterIdsAsync(
        IReadOnlyCollection<Guid> supporterUserIds,
        CancellationToken cancellationToken = default)
    {
        if (supporterUserIds.Count == 0) return new HashSet<Guid>();
        var ids = supporterUserIds.Distinct().ToArray();
        return await Entities.AsNoTracking()
            .Where(RescueCoordinationRules.Busy(DateTime.UtcNow))
            .Where(rescue => ids.Contains(rescue.SupporterUserId))
            .Select(rescue => rescue.SupporterUserId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);
    }

    public Task<RescueRequest?> GetArrivalCandidateAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default) =>
        Entities
            .Include(rescue => rescue.SosRequest)
            .Where(rescue => rescue.SupporterUserId == supporterUserId &&
                (rescue.Status == "accepted" || rescue.Status == "en_route") &&
                (rescue.SosRequest.Status == "pending" || rescue.SosRequest.Status == "active"))
            .OrderByDescending(rescue => rescue.RespondedAt)
            .ThenByDescending(rescue => rescue.AssignedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<RescueRequest?> GetDetailAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking()
            .Include(rescue => rescue.SosRequest)
                .ThenInclude(sos => sos.RequesterUser)
            .SingleOrDefaultAsync(
                rescue => rescue.RescueRequestId == rescueRequestId &&
                    rescue.SupporterUserId == supporterUserId &&
                    (rescue.Status == "accepted" || rescue.Status == "en_route" ||
                     rescue.Status == "arrived" || rescue.Status == "reserved" ||
                     rescue.Status == "pending_review" ||
                     rescue.Status == "completed" || rescue.Status == "rejected" ||
                     rescue.Status == "cancelled"),
                cancellationToken);

    public async Task<(IReadOnlyList<RescueRequest> Items, int TotalCount)> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = Entities.AsNoTracking()
            .Where(rescue => rescue.SupporterUserId == supporterUserId);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(rescue => rescue.SosRequest)
                .ThenInclude(sos => sos.RequesterUser)
            .OrderByDescending(rescue => rescue.AssignedAt)
            .ThenByDescending(rescue => rescue.RescueRequestId)
            .Skip(checked((page - 1) * pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<RescueRequest> Items, int TotalCount)> GetPendingReviewAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = Entities.AsNoTracking().Where(rescue => rescue.Status == "pending_review");
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(rescue => rescue.SupporterUser)
            .Include(rescue => rescue.SosRequest)
                .ThenInclude(sos => sos.RequesterUser)
            .OrderBy(rescue => rescue.CompletionSubmittedAt)
            .ThenBy(rescue => rescue.RescueRequestId)
            .Skip(checked((page - 1) * pageSize))
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public Task<RescueRequest?> GetReviewDetailAsync(
        Guid rescueRequestId,
        CancellationToken cancellationToken = default) =>
        Entities.AsNoTracking()
            .Include(rescue => rescue.SupporterUser)
            .Include(rescue => rescue.DispatcherStaff)
            .Include(rescue => rescue.SosRequest)
                .ThenInclude(sos => sos.RequesterUser)
            .SingleOrDefaultAsync(rescue => rescue.RescueRequestId == rescueRequestId,
                cancellationToken);

    public async Task<RescueRewardPolicyData?> GetRewardPolicyDataAsync(
        Guid rescueRequestId,
        DateTime pairWindowStart,
        DateTime historyWindowStart,
        DateTime dayStart,
        DateTime dayEnd,
        CancellationToken cancellationToken = default)
    {
        var rescue = await GetReviewDetailAsync(rescueRequestId, cancellationToken);
        if (rescue is null) return null;

        var supporterId = rescue.SupporterUserId;
        var requesterId = rescue.SosRequest.RequesterUserId;
        var supporterRewards = await DbContext.SupportPointHistories.AsNoTracking()
            .Include(history => history.RescueRequest!)
                .ThenInclude(assignment => assignment.SosRequest)
                    .ThenInclude(sos => sos.RequesterUser)
            .Where(history => history.SupporterUserId == supporterId &&
                history.EventType == "rescue_reward" &&
                history.PointDelta > 0 &&
                history.RescueRequestId != null &&
                history.CreatedAt >= historyWindowStart)
            .OrderByDescending(history => history.CreatedAt)
            .ThenByDescending(history => history.SupportPointHistoryId)
            .ToListAsync(cancellationToken);
        var samePairRewards = supporterRewards
            .Where(history => history.RescueRequest!.SosRequest.RequesterUserId == requesterId)
            .ToArray();
        var reciprocalRewards = await DbContext.SupportPointHistories.AsNoTracking()
            .CountAsync(history => history.SupporterUserId == requesterId &&
                history.EventType == "rescue_reward" &&
                history.PointDelta > 0 &&
                history.RescueRequestId != null &&
                history.CreatedAt >= historyWindowStart &&
                history.RescueRequest!.SosRequest.RequesterUserId == supporterId,
                cancellationToken);
        var pointsAwardedToday = supporterRewards
            .Where(history => history.CreatedAt >= dayStart && history.CreatedAt < dayEnd)
            .Sum(history => history.PointDelta);

        return new RescueRewardPolicyData(
            rescue,
            pointsAwardedToday,
            samePairRewards.Count(history => history.CreatedAt >= pairWindowStart),
            samePairRewards.FirstOrDefault()?.CreatedAt,
            samePairRewards.Length,
            reciprocalRewards,
            supporterRewards.Count,
            supporterRewards.Select(history =>
                    history.RescueRequest!.SosRequest.RequesterUserId)
                .Distinct()
                .Count(),
            supporterRewards.Take(10).ToArray());
    }

    public async Task<RescueReviewPersistenceResult?> ReviewCompletionAsync(
        Guid rescueRequestId,
        Guid dispatcherStaffId,
        bool approved,
        string? reviewNote,
        int rewardPoints,
        int dailyPointCap,
        DateTime pairWindowStart,
        DateTime dayStart,
        DateTime dayEnd,
        bool overridePairLimit,
        string? overrideReason,
        DateTime reviewedAt,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await DbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await DbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM rescue_request WHERE rescue_request_id = {rescueRequestId} FOR UPDATE",
                cancellationToken);
            var rescue = await Entities
                .Include(item => item.SosRequest)
                .SingleOrDefaultAsync(
                item => item.RescueRequestId == rescueRequestId,
                cancellationToken);
            if (rescue is null) return null;
            if (rescue.Status != "pending_review")
                throw new InvalidOperationException("This rescue completion has already been reviewed.");

            await DbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM app_user WHERE app_user_id = {rescue.SupporterUserId} FOR UPDATE",
                cancellationToken);

            var pairRewardExists = false;
            var pointsAwardedToday = 0;
            var awardedPoints = 0;
            var supporterDemoted = false;
            string? supporterLifecycleChangeType = null;
            if (approved)
            {
                pairRewardExists = await DbContext.SupportPointHistories.AnyAsync(history =>
                    history.SupporterUserId == rescue.SupporterUserId &&
                    history.EventType == "rescue_reward" &&
                    history.PointDelta > 0 &&
                    history.CreatedAt >= pairWindowStart &&
                    history.RescueRequestId != null &&
                    history.RescueRequest!.SosRequest.RequesterUserId == rescue.SosRequest.RequesterUserId,
                    cancellationToken);
                if (pairRewardExists && !overridePairLimit)
                    throw new InvalidOperationException(
                        "This Customer-Supporter pair already received a rescue reward in the last 24 hours.");

                pointsAwardedToday = await DbContext.SupportPointHistories
                    .Where(history => history.SupporterUserId == rescue.SupporterUserId &&
                        history.EventType == "rescue_reward" &&
                        history.PointDelta > 0 &&
                        history.CreatedAt >= dayStart && history.CreatedAt < dayEnd)
                    .SumAsync(history => (int?)history.PointDelta, cancellationToken) ?? 0;
                if (pointsAwardedToday + rewardPoints > dailyPointCap)
                    throw new InvalidOperationException(
                        $"This Supporter has reached the daily rescue reward limit of {dailyPointCap} points.");
            }

            rescue.DispatcherStaffId = dispatcherStaffId;
            rescue.ReviewedAt = reviewedAt;
            rescue.ReviewNote = reviewNote;
            rescue.Status = approved ? "completed" : "rejected";
            rescue.CompletedAt = approved ? reviewedAt : null;

            if (approved)
            {
                var performance = await DbContext.SupporterPerformances.SingleOrDefaultAsync(
                    item => item.SupporterUserId == rescue.SupporterUserId,
                    cancellationToken);
                if (performance is null)
                {
                    performance = new SupporterPerformance
                    {
                        SupporterUserId = rescue.SupporterUserId,
                        UpdatedAt = reviewedAt
                    };
                    await DbContext.SupporterPerformances.AddAsync(performance, cancellationToken);
                }

                performance.CompletedRescues++;
                var pointChange = SupportPointPolicy.Apply(
                    performance.CurrentSupportPoints,
                    rewardPoints);
                awardedPoints = pointChange.AppliedDelta;
                performance.CurrentSupportPoints = pointChange.NewBalance;
                performance.UpdatedAt = reviewedAt;
                if (pointChange.AppliedDelta > 0)
                {
                    var rewardHistory = new SupportPointHistory
                    {
                        SupportPointHistoryId = Guid.CreateVersion7(),
                        SupporterUserId = rescue.SupporterUserId,
                        RescueRequestId = rescue.RescueRequestId,
                        PointDelta = pointChange.AppliedDelta,
                        BalanceAfter = performance.CurrentSupportPoints,
                        EventType = "rescue_reward",
                        Reason = pairRewardExists && overridePairLimit
                            ? $"Dispatcher approved rescue completion evidence with a 24-hour pair exception: {overrideReason}"
                            : "Dispatcher approved rescue completion evidence.",
                        PerformedByStaffId = dispatcherStaffId,
                        IdempotencyKey = $"rescue-completion:{rescue.RescueRequestId:N}",
                        CreatedAt = reviewedAt
                    };
                    await DbContext.SupportPointHistories.AddAsync(rewardHistory, cancellationToken);
                    var supporterForThreshold = await DbContext.AppUsers.SingleAsync(
                        item => item.AppUserId == rescue.SupporterUserId,
                        cancellationToken);
                    var statusBeforeThreshold = supporterForThreshold.SupporterStatus;
                    await SupporterLifecyclePersistence.ApplyPointThresholdAsync(
                        DbContext, supporterForThreshold, performance,
                        rewardHistory.Reason, rewardHistory.IdempotencyKey, reviewedAt,
                        rewardHistory.SupportPointHistoryId, null, dispatcherStaffId,
                        cancellationToken,
                        allowReinstatementProbationCompletion:
                            rescue.DispatcherStaffId.HasValue &&
                            string.Equals(supporterForThreshold.SupporterStatus, "probation",
                                StringComparison.OrdinalIgnoreCase));
                    if (!string.Equals(statusBeforeThreshold, supporterForThreshold.SupporterStatus,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        supporterLifecycleChangeType = "probation_completed";
                    }
                }

                var supporter = await DbContext.AppUsers.SingleAsync(
                    item => item.AppUserId == rescue.SupporterUserId,
                    cancellationToken);
                var wasPending = string.Equals(
                    supporter.SupporterStatus, "demotion_pending", StringComparison.OrdinalIgnoreCase);
                await SupporterLifecyclePersistence.FinalizePendingDemotionAsync(
                    DbContext, supporter, performance, rescue.RescueRequestId, reviewedAt,
                    cancellationToken);
                supporterDemoted = wasPending && string.Equals(
                    supporter.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase);
                if (supporterDemoted)
                    supporterLifecycleChangeType = "pending_demotion_finalized";
            }

            await DbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new RescueReviewPersistenceResult(
                rescue,
                awardedPoints,
                approved && pairRewardExists && overridePairLimit,
                supporterDemoted,
                supporterLifecycleChangeType);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
