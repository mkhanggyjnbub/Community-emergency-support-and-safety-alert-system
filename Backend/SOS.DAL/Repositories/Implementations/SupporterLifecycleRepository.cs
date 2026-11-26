using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.DAL.Repositories.Implementations;

public sealed class SupporterLifecycleRepository(SosDbContext db) : ISupporterLifecycleRepository
{
    public Task<SupporterLifecycleRegistrationData?> GetRegistrationDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.SupporterPerformances.AsNoTracking()
            .Where(item => item.SupporterUserId == userId)
            .Select(item => new SupporterLifecycleRegistrationData(
                item.CurrentSupportPoints,
                item.LifecycleData))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasPendingPointRestoreAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.PointRestoreRequests.AsNoTracking().AnyAsync(
            item => item.RequesterUserId == userId &&
                    item.SupportPointHistoryId != null &&
                    item.Status == "pending",
            cancellationToken);

    public async Task ReinstateAsync(
        AppUser applicant,
        SupporterRegistration registration,
        Guid dispatcherStaffId,
        string reason,
        DateTime effectiveAt,
        CancellationToken cancellationToken = default)
    {
        var performance = await db.SupporterPerformances
            .FromSqlInterpolated(
                $"SELECT * FROM supporter_performance WHERE supporter_user_id = {applicant.AppUserId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException(
                "The demoted account is missing its Supporter performance record.");
        var demotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(performance.LifecycleData)
            ?? throw new InvalidOperationException(
                "The account does not have an unreinstated demotion event.");
        if (registration.DemotionEventId != demotion.EventId)
            throw new InvalidOperationException(
                "The application is not linked to the latest unreinstated demotion event.");

        var oldBalance = performance.CurrentSupportPoints;
        var pointDelta = 50 - oldBalance;
        Guid? historyId = null;
        if (pointDelta != 0)
        {
            var history = new SupportPointHistory
            {
                SupportPointHistoryId = Guid.CreateVersion7(),
                SupporterUserId = applicant.AppUserId,
                PointDelta = pointDelta,
                BalanceAfter = 50,
                EventType = SupportPointEventTypes.ReinstatementAdjustment,
                Reason = reason,
                PerformedByStaffId = dispatcherStaffId,
                IdempotencyKey = $"supporter-reinstatement:{registration.RegistrationId:N}",
                CreatedAt = effectiveAt
            };
            historyId = history.SupportPointHistoryId;
            await db.SupportPointHistories.AddAsync(history, cancellationToken);
        }

        performance.CurrentSupportPoints = 50;
        performance.LifecycleData = SupporterLifecycleJson.Append(
            performance.LifecycleData,
            new SupporterLifecycleEvent(
                Guid.CreateVersion7(), "reinstated",
                applicant.UserType, applicant.SupporterStatus,
                "Supporter", "probation", 50, applicant.CredibilityScore,
                historyId, null, registration.RegistrationId,
                "REINSTATEMENT_APPROVED", reason, dispatcherStaffId,
                effectiveAt, $"supporter-reinstatement:{registration.RegistrationId:N}"),
            effectiveAt);
        performance.UpdatedAt = effectiveAt;
        applicant.UserType = "Supporter";
        applicant.SupporterStatus = "probation";
        applicant.IsAvailableForSupport = false;
        applicant.UpdatedAt = effectiveAt;
    }
}
