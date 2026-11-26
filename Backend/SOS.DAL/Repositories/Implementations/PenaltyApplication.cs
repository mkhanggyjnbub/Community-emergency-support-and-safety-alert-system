using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.Shared.Constants;
namespace SOS.DAL.Repositories.Implementations;

internal static class PenaltyApplication
{
    internal static readonly TimeSpan AppealPeriod = TimeSpan.FromDays(7);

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
        try
        {
            ViolationEnforcementRepository.ValidateTargetActor(penalty.Behavior, user);
        }
        catch (InvalidOperationException exception) when (sourceReportId.HasValue)
        {
            throw new ArgumentException(exception.Message, exception);
        }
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
            AppealDeadline = now + AppealPeriod,
            AccountSuspensionFrom = penalty.IsPermanentSuspension || penalty.SuspensionMinutes > 0 ? now + AppealPeriod : null,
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
                EventType = SupportPointEventTypes.ViolationPenalty,
                Reason = reason,
                PerformedByStaffId = handledByStaffId,
                IdempotencyKey = $"violation:{record.ViolationRecordId}:support-point",
                CreatedAt = now
            };
            await db.SupportPointHistories.AddAsync(supportHistory, cancellationToken);
            // Timed Supporter suspension uses the existing low-balance rule and leaves active missions intact.
            if (!HardDemotionBehaviorCodes.Contains(penalty.Behavior.BehaviorCode))
            {
                var previousEnd = user.SupporterSuspendedUntil;
                SupporterPointSuspension.ApplyAfterDeduction(user, supporterPerformance.CurrentSupportPoints, now);
                if (user.SupporterSuspendedUntil != previousEnd)
                {
                    record.SupporterSuspensionUntil = user.SupporterSuspendedUntil;
                    await NotifyDispatcherOfSuspendedSupporterAsync(db, user, record, now, cancellationToken);
                }
            }
            if (record.SupporterSuspensionUntil is null && !(user.SupporterSuspendedUntil > now))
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

        if (record.AccountSuspensionFrom is not null)
            await PenaltyAppealSchedule.RefreshAsync(db, user, now, cancellationToken);

        return record;
    }
    private static async Task NotifyDispatcherOfSuspendedSupporterAsync(SosDbContext db, AppUser user,
        ViolationRecord violation, DateTime now, CancellationToken ct)
    {
        var hasOngoingRescue = await db.RescueRequests.AnyAsync(item => item.SupporterUserId == user.AppUserId &&
            (item.Status == "accepted" || item.Status == "en_route" || item.Status == "arrived" ||
             item.Status == "pending_review"), ct);
        if (!hasOngoingRescue) return;

        var dispatchers = await db.Staff.Where(staff => staff.Position == "Dispatcher" && staff.Status == "active")
            .Select(staff => staff.StaffId).ToListAsync(ct);
        if (dispatchers.Count == 0) return;
        var id = Guid.NewGuid();
        db.Notifications.Add(new Notification
        {
            NotificationId = id, NotificationType = "supporter_suspension_handover",
            Title = "Active rescue needs dispatcher review",
            Content = "A Supporter with an ongoing rescue has been suspended from taking new requests. Review the assignment and arrange support if needed.",
            CreatedAt = now, SentAt = now, LifecycleStatus = "sent",
            TargetType = "violation_record", TargetId = violation.ViolationRecordId,
            NotificationRecipients = dispatchers.Select(staffId => new NotificationRecipient
            {
                RecipientId = Guid.NewGuid(), StaffId = staffId, DeliveryStatus = "pending"
            }).ToList()
        });
    }

    internal static int CalculateAppliedSupportPointDeduction(
        AppUser user, Penalty penalty, int currentSupportPoints)
    {
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase)) return 0;
        return ViolationEnforcementRepository.CalculateAppliedDeduction(
            penalty.SupportPointDeduction, currentSupportPoints);
    }
}
