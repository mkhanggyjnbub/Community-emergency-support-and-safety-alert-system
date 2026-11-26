using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

internal static class SupporterLifecyclePersistence
{
    private static readonly string[] OngoingRescueStatuses =
        ["reserved", "accepted", "en_route", "arrived", "pending_review"];

    internal static async Task ApplyPointThresholdAsync(
        SosDbContext db,
        AppUser user,
        SupporterPerformance performance,
        string reason,
        string idempotencyKey,
        DateTime effectiveAt,
        Guid? supportPointHistoryId,
        Guid? violationRecordId,
        Guid? performedByStaffId,
        CancellationToken cancellationToken,
        bool allowReinstatementProbationCompletion = false)
    {
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase)) return;

        if (performance.CurrentSupportPoints >= 50 &&
            string.Equals(user.SupporterStatus, "probation", StringComparison.OrdinalIgnoreCase) &&
            (allowReinstatementProbationCompletion ||
             !SupporterLifecycleJson.HasOpenReinstatementProbation(performance.LifecycleData)))
        {
            AppendTransition(performance, user, "probation_completed", "Supporter", "active",
                "SUPPORT_POINTS_RECOVERED", reason, idempotencyKey + ":active", effectiveAt,
                supportPointHistoryId, violationRecordId, null, performedByStaffId);
            user.SupporterStatus = "active";
            user.UpdatedAt = effectiveAt;
            return;
        }

        if (performance.CurrentSupportPoints is >= 30 and < 50 &&
            string.Equals(user.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase))
        {
            AppendTransition(performance, user, "probation_started", "Supporter", "probation",
                "LOW_SUPPORT_POINTS_WARNING", reason, idempotencyKey + ":probation", effectiveAt,
                supportPointHistoryId, violationRecordId, null, performedByStaffId);
            user.SupporterStatus = "probation";
            user.IsAvailableForSupport = false;
            user.UpdatedAt = effectiveAt;
            return;
        }

        if (performance.CurrentSupportPoints >= 30 ||
            string.Equals(user.SupporterStatus, "demotion_pending", StringComparison.OrdinalIgnoreCase)) return;

        var hasOngoingRescue = await db.RescueRequests.AsNoTracking().AnyAsync(
            item => item.SupporterUserId == user.AppUserId && OngoingRescueStatuses.Contains(item.Status),
            cancellationToken);
        if (hasOngoingRescue)
        {
            AppendTransition(performance, user, "demotion_pending", "Supporter", "demotion_pending",
                "LOW_SUPPORT_POINTS_PENDING_HANDOVER", reason, idempotencyKey + ":pending", effectiveAt,
                supportPointHistoryId, violationRecordId, null, performedByStaffId);
            user.SupporterStatus = "demotion_pending";
            user.IsAvailableForSupport = false;
            user.UpdatedAt = effectiveAt;
            return;
        }

        await DemoteAsync(db, user, performance, "automatic_demotion", reason,
            "LOW_SUPPORT_POINTS", idempotencyKey + ":demoted", effectiveAt, supportPointHistoryId,
            violationRecordId, null, performedByStaffId, cancellationToken);
    }

    internal static async Task ApplyApprovedRestorationAsync(
        SosDbContext db,
        AppUser user,
        SupporterPerformance performance,
        Guid sourceDeductionHistoryId,
        Guid restorationHistoryId,
        Guid restoreRequestId,
        string reason,
        DateTime effectiveAt,
        Guid reviewerStaffId,
        CancellationToken cancellationToken)
    {
        if (performance.CurrentSupportPoints < 30) return;

        var events = SupporterLifecycleJson.ReadEvents(performance.LifecycleData);
        if (string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(user.SupporterStatus, "demotion_pending", StringComparison.OrdinalIgnoreCase))
        {
            var latestPendingDemotion = events.FirstOrDefault(item =>
                item.EventType == "demotion_pending");
            if (latestPendingDemotion?.SupportPointHistoryId != sourceDeductionHistoryId) return;

            var restoredStatus = performance.CurrentSupportPoints >= 50 ? "active" : "probation";
            AppendTransition(performance, user, "pending_demotion_cancelled", "Supporter", restoredStatus,
                "SUPPORT_POINTS_RESTORED", reason,
                $"support-point-restore:{restoreRequestId:N}:pending-cancelled", effectiveAt,
                restorationHistoryId, null, null, reviewerStaffId);
            user.SupporterStatus = restoredStatus;
            user.IsAvailableForSupport = false;
            user.UpdatedAt = effectiveAt;
            performance.UpdatedAt = effectiveAt;
            return;
        }

        if (!string.Equals(user.UserType, "Customer", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(user.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase)) return;

        var latestDemotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(performance.LifecycleData);
        if (latestDemotion is null || latestDemotion.EventType != "automatic_demotion" ||
            latestDemotion.ViolationRecordId.HasValue) return;
        var latestPendingBeforeDemotion = events
            .Where(item => item.EventType == "demotion_pending" &&
                           item.EffectiveAt <= latestDemotion.EffectiveAt)
            .OrderByDescending(item => item.EffectiveAt)
            .FirstOrDefault();
        var linkedToDeduction = latestDemotion.SupportPointHistoryId == sourceDeductionHistoryId ||
                                latestPendingBeforeDemotion?.SupportPointHistoryId == sourceDeductionHistoryId;
        if (!linkedToDeduction) return;

        var reversedStatus = performance.CurrentSupportPoints >= 50 ? "active" : "probation";
        AppendTransition(performance, user, "demotion_reversed", "Supporter", reversedStatus,
            "SOURCE_DEDUCTION_RESTORED", reason,
            $"support-point-restore:{restoreRequestId:N}:demotion-reversed", effectiveAt,
            restorationHistoryId, null, null, reviewerStaffId);
        user.UserType = "Supporter";
        user.SupporterStatus = reversedStatus;
        user.IsAvailableForSupport = false;
        user.UpdatedAt = effectiveAt;
        performance.UpdatedAt = effectiveAt;

        var sessions = await db.LoginDevices
            .Where(item => item.AppUserId == user.AppUserId && item.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions) session.RevokedAt = effectiveAt;
    }

    internal static async Task ReverseAppealedPenaltyAsync(SosDbContext db, AppUser user,
        SupporterPerformance performance, Guid violationId, string reason, string key,
        DateTime now, Guid staffId, CancellationToken ct)
    {
        if (performance.CurrentSupportPoints < 30) return;
        var events = SupporterLifecycleJson.ReadEvents(performance.LifecycleData);
        var pending = user.SupporterStatus == "demotion_pending";
        var source = pending
            ? events.FirstOrDefault(item => item.EventType == "demotion_pending")?.ViolationRecordId
            : SupporterLifecycleJson.LatestUnreinstatedDemotion(performance.LifecycleData)?.ViolationRecordId;
        if (source != violationId) return;
        if (!pending && (user.UserType != "Customer" || user.SupporterStatus != "demoted")) return;

        var status = performance.CurrentSupportPoints >= 50 ? "active" : "probation";
        AppendTransition(performance, user, pending ? "pending_demotion_cancelled" : "demotion_reversed",
            "Supporter", status, "PENALTY_APPEAL_ACCEPTED", reason, key, now,
            null, violationId, null, staffId);
        user.UserType = "Supporter";
        user.SupporterStatus = status;
        user.IsAvailableForSupport = false;
        performance.UpdatedAt = now;
        if (!pending)
        {
            var sessions = await db.LoginDevices.Where(item => item.AppUserId == user.AppUserId && item.RevokedAt == null)
                .ToListAsync(ct);
            foreach (var session in sessions) session.RevokedAt = now;
        }
    }

    internal static async Task FinalizePendingDemotionAsync(
        SosDbContext db,
        AppUser user,
        SupporterPerformance performance,
        Guid completedRescueId,
        DateTime effectiveAt,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(user.SupporterStatus, "demotion_pending", StringComparison.OrdinalIgnoreCase)) return;
        var stillOngoing = await db.RescueRequests.AsNoTracking().AnyAsync(
            item => item.SupporterUserId == user.AppUserId &&
                    item.RescueRequestId != completedRescueId &&
                    OngoingRescueStatuses.Contains(item.Status),
            cancellationToken);
        if (stillOngoing) return;

        await DemoteAsync(db, user, performance, "automatic_demotion",
            "The final ongoing rescue was completed or handed over.",
            "LOW_SUPPORT_POINTS", $"demotion-final:{completedRescueId:N}", effectiveAt,
            null, null, null, null, cancellationToken);
    }

    internal static async Task DemoteAsync(
        SosDbContext db,
        AppUser user,
        SupporterPerformance performance,
        string eventType,
        string reason,
        string reasonCode,
        string idempotencyKey,
        DateTime effectiveAt,
        Guid? supportPointHistoryId,
        Guid? violationRecordId,
        Guid? registrationId,
        Guid? performedByStaffId,
        CancellationToken cancellationToken)
    {
        var fromType = user.UserType;
        var fromStatus = user.SupporterStatus;
        AppendTransition(performance, user, eventType, "Customer", "demoted", reasonCode,
            reason, idempotencyKey, effectiveAt, supportPointHistoryId, violationRecordId,
            registrationId, performedByStaffId, fromType, fromStatus);
        user.UserType = "Customer";
        user.SupporterStatus = "demoted";
        user.IsAvailableForSupport = false;
        user.UpdatedAt = effectiveAt;
        performance.UpdatedAt = effectiveAt;

        var sessions = await db.LoginDevices
            .Where(item => item.AppUserId == user.AppUserId && item.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions) session.RevokedAt = effectiveAt;
    }

    private static void AppendTransition(
        SupporterPerformance performance,
        AppUser user,
        string eventType,
        string toUserType,
        string? toSupporterStatus,
        string reasonCode,
        string reason,
        string idempotencyKey,
        DateTime effectiveAt,
        Guid? supportPointHistoryId,
        Guid? violationRecordId,
        Guid? registrationId,
        Guid? performedByStaffId,
        string? fromUserType = null,
        string? fromSupporterStatus = null)
    {
        performance.LifecycleData = SupporterLifecycleJson.Append(
            performance.LifecycleData,
            new SupporterLifecycleEvent(
                Guid.CreateVersion7(), eventType,
                fromUserType ?? user.UserType, fromSupporterStatus ?? user.SupporterStatus,
                toUserType, toSupporterStatus,
                performance.CurrentSupportPoints, user.CredibilityScore,
                supportPointHistoryId, violationRecordId, registrationId,
                reasonCode, reason, performedByStaffId, effectiveAt, idempotencyKey),
            effectiveAt);
        performance.UpdatedAt = effectiveAt;
    }
}
