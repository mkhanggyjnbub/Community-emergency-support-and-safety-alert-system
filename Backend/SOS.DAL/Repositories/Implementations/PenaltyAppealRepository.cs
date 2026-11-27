using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.DAL.Repositories.Implementations;

public sealed class PenaltyAppealRepository(SosDbContext db, TimeProvider clock) : IPenaltyAppealRepository
{
    internal static IQueryable<ViolationRecord> WithAppeals(IQueryable<ViolationRecord> query) =>
        query.Include(item => item.CredibilityHistories.Where(row =>
                row.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix)))
            .ThenInclude(row => row.PointRestoreRequests);

    private IQueryable<ViolationRecord> Visible(Guid? userId, string? role)
    {
        var query = db.ViolationRecords.Where(item => item.CredibilityHistories.Any(row =>
            row.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix)));
        if (userId.HasValue) return query.Where(item => item.UserId == userId);
        if (role is not ("Administrator" or "Dispatcher" or "MapModerator")) return query.Where(item => false);
        var visibleReports = ReportRepository.ForStaffRole(db.Reports, role).Select(report => (Guid?)report.ReportId);
        return query.Where(item => item.CredibilityHistories.Any(row => row.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix) && row.PointRestoreRequests.Any()) &&
            (item.SourceReportId == null ? role == "Administrator" : visibleReports.Contains(item.SourceReportId)));
    }

    public async Task<(IReadOnlyList<ViolationRecord> Items, int Total)> ListAsync(Guid? userId, string? role,
        string? status, string? scope, string? severity, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = Visible(userId, role).AsNoTracking();
        if (status is not null)
        {
            var stored = status == "accepted" ? "approved" : status;
            query = query.Where(item => item.CredibilityHistories.Any(row =>
                row.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix) &&
                row.PointRestoreRequests.Any(request => request.Status == stored)));
        }
        if (scope == "account") query = query.Where(item => item.AppliedPermanentSuspension || item.AppliedSuspensionMinutes > 0);
        if (scope == "supporter") query = query.Where(item => item.CredibilityHistories.Any(row => row.IdempotencyKey.StartsWith(ViolationRecord.SupporterAppealAnchorPrefix)));
        if (scope == "points") query = query.Where(item => !item.AppliedPermanentSuspension &&
            item.AppliedSuspensionMinutes == 0 && !item.CredibilityHistories.Any(row => row.IdempotencyKey.StartsWith(ViolationRecord.SupporterAppealAnchorPrefix)));
        if (severity is not null) query = query.Where(item => item.Behavior.Severity == severity);
        if (search is not null)
        {
            var term = search.ToLowerInvariant();
            query = query.Where(item => item.Behavior.BehaviorName.ToLower().Contains(term) ||
                item.User.FullName.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var items = await WithAppeals(query).Include(item => item.Behavior).Include(item => item.User)
            .OrderByDescending(item => item.CredibilityHistories
                .Where(row => row.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix))
                .SelectMany(row => row.PointRestoreRequests).Max(request => (DateTime?)request.CreatedAt) ?? item.CreatedAt)
            .ThenByDescending(item => item.ViolationRecordId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<ViolationRecord?> GetAsync(Guid id, Guid? userId, string? role, CancellationToken ct) =>
        WithAppeals(Visible(userId, role).AsNoTracking()).Include(item => item.Behavior).Include(item => item.User)
            .SingleOrDefaultAsync(item => item.ViolationRecordId == id, ct);

    public async Task<(ViolationRecord Item, string ReviewerRole)> SubmitAsync(Guid id, Guid userId, string reason, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = await LockUserAsync(userId, ct);
        var item = await LoadTrackedAsync(id, userId, null, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        now = now.AddTicks(-(now.Ticks % 10)); // Match the timestamp persisted by PostgreSQL.
        if (item.AppealSubmittedAt is not null)
            throw new InvalidOperationException("This decision has already been appealed.");
        if (now >= item.AppealDeadline)
            throw new InvalidOperationException("The appeal period has expired.");
        var anchor = item.AppealAnchor!;
        var appeal = new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(), RequesterUserId = userId,
            CredibilityHistoryId = anchor.HistoryId, RequestContent = reason,
            Status = "pending", CreatedAt = now
        };
        anchor.PointRestoreRequests.Add(appeal);
        db.PointRestoreRequests.Add(appeal);
        if (item.AccountSuspensionFrom is not null)
            await PenaltyAppealSchedule.RefreshAsync(db, user, now, ct, item);

        var role = await ReviewerRoleAsync(item.SourceReportId, ct);
        var reviewers = await db.Staff.Where(staff => staff.Position == role && staff.Status == "active")
            .Select(staff => staff.StaffId).ToListAsync(ct);
        if (reviewers.Count > 0)
            AddNotice(item, null, "penalty_appeal_submitted", "Penalty appeal submitted",
                "A user has appealed a penalty decision.", now, reviewers);
        AddNotice(item, null, "penalty_appeal_received", "Penalty appeal received",
            item.AccountSuspensionFrom is { } start
                ? $"Your account suspension is scheduled for {start:O} if the appeal is still pending." :
            "Your appeal is pending. Existing Supporter restrictions remain in effect during review.", now, []);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (item, role);
    }

    public async Task<ViolationRecord> ReviewAsync(Guid id, Guid staffId, string role, string decision, string note,
        CancellationToken ct)
    {
        var userId = await Visible(null, role).Where(item => item.ViolationRecordId == id)
            .Select(item => (Guid?)item.UserId).SingleOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Appeal not found.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = await LockUserAsync(userId, ct);
        var item = await LoadTrackedAsync(id, null, role, ct);
        var appeal = item.Appeal!;
        if (appeal.Status != "pending")
            throw new InvalidOperationException("This appeal has already been reviewed.");

        var now = clock.GetUtcNow().UtcDateTime;
        now = now.AddTicks(-(now.Ticks % 10)); // PostgreSQL stores microseconds.
        appeal.Status = decision == "accepted" ? "approved" : "rejected";
        appeal.ReviewedByStaffId = staffId;
        appeal.ReviewNote = note;
        appeal.ReviewedAt = now;
        var refund = (Credibility: 0, Support: 0);
        if (decision == "accepted")
        {
            refund = await RefundAsync(user, item, staffId, now, ct);
            appeal.RestoredPoints = refund.Credibility;
        }
        if (item.AppliedPermanentSuspension || item.AppliedSuspensionMinutes > 0)
            await PenaltyAppealSchedule.RefreshAsync(db, user, now, ct, item);
        user.UpdatedAt = now;
        var suspension = decision == "rejected" && item.AccountSuspensionFrom is { } start
            ? item.AppliedPermanentSuspension
                ? $" Account suspension begins {start:O} and is permanent."
                : $" Account suspension begins {start:O} and ends {start.AddMinutes(item.AppliedSuspensionMinutes):O}."
            : "";
        var restored = decision == "accepted"
            ? $" Restored {refund.Credibility} credibility point(s) and {refund.Support} Support Point(s). Independent penalties still apply." : "";
        AddNotice(item, staffId, "penalty_appeal_reviewed", $"Penalty appeal {decision}",
            note + suspension + restored, now, []);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return item;
    }

    public async Task AdvanceWindowsAsync(DateTime now, CancellationToken ct)
    {
        // Pending appeals created before the review deadline rule may have no stored window.
        var pendingWindows = db.PointRestoreRequests.Where(appeal => appeal.Status == "pending" &&
            appeal.CredibilityHistoryId != null &&
            appeal.CredibilityHistory!.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix) &&
            appeal.CredibilityHistory.ViolationRecord != null &&
            (appeal.CredibilityHistory.ViolationRecord.AppliedPermanentSuspension ||
             (appeal.CredibilityHistory.ViolationRecord.AppliedSuspensionMinutes > 0 &&
              appeal.CreatedAt.AddDays(ViolationRecord.AppealWindowDays)
                  .AddMinutes(appeal.CredibilityHistory.ViolationRecord.AppliedSuspensionMinutes) > now)))
            .Select(appeal => appeal.RequesterUserId);

        var ids = await db.AppUsers.AsNoTracking()
            .Where(user => !user.SuspensionIsPermanent && (user.SuspendedUntil <= now ||
                (user.SuspendedUntil == null && pendingWindows.Contains(user.AppUserId))))
            .OrderBy(user => user.SuspendedUntil).ThenBy(user => user.AppUserId).Select(user => user.AppUserId)
            .Take(100).ToListAsync(ct);
        foreach (var id in ids)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var user = await LockUserAsync(id, ct);
            if (!user.SuspensionIsPermanent && (user.SuspendedUntil == null || user.SuspendedUntil <= now))
            {
                await PenaltyAppealSchedule.RefreshAsync(db, user, now, ct);
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    private async Task<AppUser> LockUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.AppUsers.FromSqlInterpolated($"SELECT * FROM app_user WHERE app_user_id = {userId} FOR UPDATE")
            .SingleAsync(ct);
        await db.Entry(user).ReloadAsync(ct);
        return user;
    }

    private async Task<ViolationRecord> LoadTrackedAsync(Guid id, Guid? userId, string? role, CancellationToken ct) =>
        await WithAppeals(Visible(userId, role)).Include(item => item.Behavior).Include(item => item.User)
            .SingleOrDefaultAsync(item => item.ViolationRecordId == id, ct)
            ?? throw new KeyNotFoundException("Penalty decision not found.");

    private async Task<string> ReviewerRoleAsync(Guid? reportId, CancellationToken ct)
    {
        if (reportId is null) return "Administrator";
        foreach (var role in new[] { "Administrator", "Dispatcher", "MapModerator" })
            if (await ReportRepository.ForStaffRole(db.Reports, role).AnyAsync(item => item.ReportId == reportId, ct))
                return role;
        return "Administrator";
    }

    private async Task<(int Credibility, int Support)> RefundAsync(AppUser user, ViolationRecord item, Guid staffId, DateTime now, CancellationToken ct)
    {
        var reason = "Accepted penalty appeal: " + item.Behavior.BehaviorName;
        var key = $"penalty-appeal:{item.ViolationRecordId:N}";
        var delta = Math.Min(item.AppliedCredibilityDeduction, Math.Max(0, 100 - user.CredibilityScore));
        if (delta > 0)
        {
            user.CredibilityScore += delta;
            db.CredibilityHistories.Add(new CredibilityHistory
            {
                HistoryId = Guid.NewGuid(), UserId = user.AppUserId, ViolationRecordId = item.ViolationRecordId,
                PointDelta = delta, BalanceAfter = user.CredibilityScore, Reason = reason, CreatedAt = now,
                IdempotencyKey = key
            });
        }

        var performance = await db.SupporterPerformances
            .FromSqlInterpolated($"SELECT * FROM supporter_performance WHERE supporter_user_id = {user.AppUserId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (performance is null) return (delta, 0);
        var change = SupportPointPolicy.Apply(performance.CurrentSupportPoints, item.AppliedSupportPointDeduction);
        if (change.AppliedDelta > 0)
        {
            performance.CurrentSupportPoints = change.NewBalance;
            performance.UpdatedAt = now;
            db.SupportPointHistories.Add(new SupportPointHistory
            {
                SupportPointHistoryId = Guid.NewGuid(), SupporterUserId = user.AppUserId,
                PointDelta = change.AppliedDelta, BalanceAfter = performance.CurrentSupportPoints,
                EventType = SupportPointEventTypes.ManualAdjustment, PerformedByStaffId = staffId,
                Reason = reason, CreatedAt = now, IdempotencyKey = key
            });
        }
        if (item.SupporterSuspensionUntil is { } supporterEnd && user.SupporterSuspendedUntil == supporterEnd &&
            user.UserType == "Supporter" && user.SupporterStatus == "suspended")
        {
            user.SupporterSuspendedUntil = null;
            user.SupporterStatus = "active";
            user.IsAvailableForSupport = false;
            await SupporterLifecyclePersistence.ApplyPointThresholdAsync(db, user, performance, reason, key,
                now, null, null, staffId, ct);
        }
        await SupporterLifecyclePersistence.ReverseAppealedPenaltyAsync(
            db, user, performance, item.ViolationRecordId, reason, key, now, staffId, ct);
        return (delta, change.AppliedDelta);
    }

    private void AddNotice(ViolationRecord item, Guid? reviewerId, string type, string title, string content,
        DateTime now, IReadOnlyList<Guid> reviewers)
    {
        var notification = new Notification
        {
            NotificationId = Guid.NewGuid(), CreatedByStaffId = reviewerId,
            CreatedByAppUserId = reviewerId is null ? item.UserId : null,
            NotificationType = type, Title = title, Content = content, CreatedAt = now,
            SentAt = now, LifecycleStatus = "sent", TargetType = "violation_record", TargetId = item.ViolationRecordId
        };
        if (reviewers.Count == 0) notification.NotificationRecipients.Add(new NotificationRecipient
        {
            RecipientId = Guid.NewGuid(), AppUserId = item.UserId, DeliveryStatus = "pending"
        });
        foreach (var id in reviewers)
            notification.NotificationRecipients.Add(new NotificationRecipient
            {
                RecipientId = Guid.NewGuid(), StaffId = id, DeliveryStatus = "pending"
            });
        db.Notifications.Add(notification);
    }
}
