using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
namespace SOS.DAL.Repositories.Implementations;

internal static class PenaltyApplication
{
    private static readonly HashSet<string> HardDemotionBehaviorCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "SUPPORTER_MONEY_EXTORTION",
        "SUPPORTER_ABANDON_MISSION",
        "SUPPORTER_UNSAFE_RESCUE_CONDUCT"
    };

    internal static async Task<ViolationRecord> ApplyAsync(SosDbContext db, AppUser user, Penalty penalty,
        Guid? handledByStaffId, Guid? sourceReportId, string reason, string idempotencyKey, DateTime now, CancellationToken cancellationToken)
    {
        if (penalty.CredibilityDeduction < 0 || penalty.SupportPointDeduction < 0 || penalty.SuspensionMinutes < 0)
            throw new ArgumentException("Penalty amounts cannot be negative.");
        // Share the row lock across report and direct enforcement paths.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM app_user WHERE app_user_id = {user.AppUserId} FOR UPDATE", cancellationToken);
        await db.Entry(user).ReloadAsync(cancellationToken);
        ViolationEnforcementRepository.ValidateTargetActor(penalty.Behavior, user);
        var userId = user.AppUserId;
        var penaltyId = penalty.PenaltyId;

        var appliedCredibilityDeduction = ViolationEnforcementRepository.CalculateAppliedDeduction(
            penalty.CredibilityDeduction,
            user.CredibilityScore);
        var appliedSupportPointDeduction = 0;
        SupporterPerformance? supporterPerformance = null;

        if (penalty.SupportPointDeduction > 0 && string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
        {
            supporterPerformance = await db.SupporterPerformances
                .FromSqlInterpolated($"SELECT * FROM supporter_performance WHERE supporter_user_id = {userId} FOR UPDATE")
                .FirstOrDefaultAsync(
                    item => item.SupporterUserId == userId,
                    cancellationToken)
                ?? throw new InvalidOperationException(
                    $"Supporter performance for user '{userId}' was not found.");
            await db.Entry(supporterPerformance).ReloadAsync(cancellationToken);

            appliedSupportPointDeduction = CalculateAppliedSupportPointDeduction(
                user, penalty, supporterPerformance.CurrentSupportPoints);
        }

        var record = new ViolationRecord
        {
            ViolationRecordId = Guid.NewGuid(),
            UserId = userId,
            BehaviorId = penalty.BehaviorId,
            PenaltyId = penaltyId,
            SourceReportId = sourceReportId,
            HandledByStaffId = handledByStaffId,
            Status = "valid",
            AppliedCredibilityDeduction = appliedCredibilityDeduction,
            AppliedSupportPointDeduction = appliedSupportPointDeduction,
            AppliedSuspensionMinutes = penalty.SuspensionMinutes,
            AppliedPermanentSuspension = penalty.IsPermanentSuspension,
            Reason = reason,
            CreatedAt = now,
            ResolvedAt = now
        };
        await db.ViolationRecords.AddAsync(record, cancellationToken);

        if (appliedCredibilityDeduction > 0)
        {
            user.CredibilityScore -= appliedCredibilityDeduction;
        }

        // Keep one credibility history row as the idempotency anchor even for
        // support-point-only or suspension-only penalties.
        await db.CredibilityHistories.AddAsync(new CredibilityHistory
        {
            HistoryId = Guid.NewGuid(),
            UserId = userId,
            ViolationRecordId = record.ViolationRecordId,
            PointDelta = -appliedCredibilityDeduction,
            BalanceAfter = user.CredibilityScore,
            Reason = reason,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now
        }, cancellationToken);

        if (supporterPerformance is not null && appliedSupportPointDeduction > 0)
        {
            supporterPerformance.CurrentSupportPoints -= appliedSupportPointDeduction;
            supporterPerformance.UpdatedAt = now;
            var supportHistory = new SupportPointHistory
            {
                SupportPointHistoryId = Guid.NewGuid(),
                SupporterUserId = userId,
                ViolationRecordId = record.ViolationRecordId,
                PointDelta = -appliedSupportPointDeduction,
                BalanceAfter = supporterPerformance.CurrentSupportPoints,
                EventType = SupportPointHistoryEventTypes.ViolationPenalty,
                Reason = reason,
                PerformedByStaffId = handledByStaffId,
                IdempotencyKey = $"violation:{record.ViolationRecordId}:support-point",
                CreatedAt = now
            };
            await db.SupportPointHistories.AddAsync(supportHistory, cancellationToken);
            await SupporterLifecyclePersistence.ApplyPointThresholdAsync(
                db, user, supporterPerformance, reason, idempotencyKey, now,
                supportHistory.SupportPointHistoryId, record.ViolationRecordId,
                handledByStaffId, cancellationToken);
        }

        if (string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) &&
            HardDemotionBehaviorCodes.Contains(penalty.Behavior.BehaviorCode))
        {
            supporterPerformance ??= await db.SupporterPerformances
                .FromSqlInterpolated(
                    $"SELECT * FROM supporter_performance WHERE supporter_user_id = {userId} FOR UPDATE")
                .SingleAsync(cancellationToken);
            await SupporterLifecyclePersistence.DemoteAsync(
                db, user, supporterPerformance, "hard_demotion", reason,
                penalty.Behavior.BehaviorCode,
                idempotencyKey + ":hard-demotion", now, null,
                record.ViolationRecordId, null, handledByStaffId, cancellationToken);
        }

        user.UpdatedAt = now;

        ApplySuspension(user, penalty, now);

        if (penalty.IsPermanentSuspension || penalty.SuspensionMinutes > 0)
        {
            var activeDevices = await db.LoginDevices
                .Where(item => item.AppUserId == userId && item.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var device in activeDevices)
            {
                device.RevokedAt = now;
            }
        }


        return record;
    }
    internal static int CalculateAppliedSupportPointDeduction(
        AppUser user, Penalty penalty, int currentSupportPoints)
    {
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase)) return 0;
        return ViolationEnforcementRepository.CalculateAppliedDeduction(
            penalty.SupportPointDeduction, currentSupportPoints);
    }

    internal static void ApplySuspension(AppUser user, Penalty penalty, DateTime now)
    {
        if (penalty.IsPermanentSuspension)
        {
            user.Status = "suspended";
            user.SuspensionIsPermanent = true;
            user.SuspendedUntil = null;
        }
        else if (penalty.SuspensionMinutes > 0 && !user.SuspensionIsPermanent)
        {
            var newSuspensionEnd = now.AddMinutes(penalty.SuspensionMinutes);
            user.Status = "suspended";
            // A temporary penalty must never downgrade an existing permanent suspension.
            user.SuspendedUntil = user.SuspendedUntil is { } currentEnd && currentEnd > newSuspensionEnd
                ? currentEnd
                : newSuspensionEnd;
        }

    }
}
