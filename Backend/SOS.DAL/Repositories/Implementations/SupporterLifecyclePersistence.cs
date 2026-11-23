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
        CancellationToken cancellationToken)
    {
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase)) return;

        if (performance.CurrentSupportPoints >= 50 &&
            string.Equals(user.SupporterStatus, "probation", StringComparison.OrdinalIgnoreCase) &&
            !SupporterLifecycleJson.HasOpenReinstatementProbation(performance.LifecycleData))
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
