using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class CredibilityAccessRuleRepository(SosDbContext db) : ICredibilityAccessRuleRepository
{
    private static readonly JsonSerializerOptions AuditJson = new(JsonSerializerDefaults.Web);

    public async Task<CredibilityRestrictionRule?> GetEffectiveAsync(string featureCode, int score, DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var rules = await db.CredibilityRestrictionRules.AsNoTracking()
            .Where(rule => rule.ActionCode == featureCode
                && rule.MinScore <= score && rule.MaxScore >= score)
            .OrderByDescending(rule => rule.EffectiveFrom)
            .ThenByDescending(rule => rule.Version)
            .ToListAsync(cancellationToken);
        var effective = rules.FirstOrDefault(rule => rule.IsActive && rule.EffectiveFrom <= utcNow);
        if (effective is not null) return effective;

        // An in-place update may schedule the same scoped rule for the future.
        // Until that instant, serve the audited previous version instead of
        // silently dropping to a different fallback policy.
        foreach (var future in rules.Where(rule => rule.IsActive && rule.EffectiveFrom > utcNow))
        {
            var history = await db.CredibilityRestrictionRuleHistories.AsNoTracking()
                .Where(item => item.RestrictionRuleId == future.RestrictionRuleId
                    && item.NewVersion == future.Version)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            var previous = history is null
                ? null
                : JsonSerializer.Deserialize<RuleSnapshot>(history.OldValues, AuditJson);
            if (previous is { IsActive: true } && previous.EffectiveFrom <= utcNow
                && previous.MinScore <= score && previous.MaxScore >= score)
                return FromSnapshot(previous, future);
        }
        return null;
    }

    public async Task<IReadOnlyList<CredibilityRestrictionRule>> GetAllAsync(
        CancellationToken cancellationToken = default) =>
        await db.CredibilityRestrictionRules.AsNoTracking()
            .OrderBy(rule => rule.ActionCode).ThenByDescending(rule => rule.MinScore)
            .ToListAsync(cancellationToken);

    public Task<CredibilityRestrictionRule?> GetByIdAsync(Guid ruleId,
        CancellationToken cancellationToken = default) =>
        db.CredibilityRestrictionRules.AsNoTracking()
            .FirstOrDefaultAsync(rule => rule.RestrictionRuleId == ruleId, cancellationToken);

    public async Task<IReadOnlyList<CredibilityRestrictionRuleHistory>> GetHistoryAsync(Guid ruleId,
        CancellationToken cancellationToken = default) =>
        await db.CredibilityRestrictionRuleHistories.AsNoTracking()
            .Include(history => history.UpdatedByStaff)
            .Where(history => history.RestrictionRuleId == ruleId)
            .OrderByDescending(history => history.NewVersion)
            .ToListAsync(cancellationToken);

    public async Task<CredibilityAccessRuleUpdateResult> UpdateAsync(
        Guid ruleId,
        Guid staffId,
        CredibilityAccessRuleUpdate update,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var rule = await db.CredibilityRestrictionRules
            .FromSqlInterpolated($"SELECT * FROM credibility_restriction_rule WHERE restriction_rule_id = {ruleId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (rule is null)
            return new(CredibilityAccessRuleUpdateOutcome.NotFound, null, null);
        if (rule.Version != update.ExpectedVersion)
            return new(CredibilityAccessRuleUpdateOutcome.VersionConflict, rule, null);

        var changed = !string.Equals(rule.AccessType, update.AccessType, StringComparison.Ordinal)
            || rule.MaxUsage != update.MaxUsage
            || rule.WindowMinutes != update.WindowMinutes
            || rule.IsActive != update.IsActive
            || rule.EffectiveFrom != update.EffectiveFrom
            || !string.Equals(rule.Description, update.Description, StringComparison.Ordinal);
        if (!changed)
            return new(CredibilityAccessRuleUpdateOutcome.NoChange, rule, null);

        var oldValues = Snapshot(rule);
        var previousVersion = rule.Version;
        rule.AccessType = update.AccessType;
        rule.MaxUsage = update.MaxUsage;
        rule.WindowMinutes = update.WindowMinutes;
        rule.IsActive = update.IsActive;
        rule.EffectiveFrom = update.EffectiveFrom;
        rule.Description = update.Description;
        rule.UpdatedByStaffId = staffId;
        rule.UpdatedAt = utcNow;
        rule.Version++;

        var notificationId = Guid.CreateVersion7();
        db.Notifications.Add(new Notification
        {
            NotificationId = notificationId,
            CreatedByStaffId = staffId,
            NotificationType = "credibility_access_changed",
            Title = update.NotificationTitle,
            Content = $"{update.NotificationContent}\n\nPolicy: {rule.ActionCode} / " +
                $"{rule.MinScore}-{rule.MaxScore} points / {rule.AccessType}. " +
                $"Effective from {rule.EffectiveFrom:O}.",
            TargetType = "credibility_restriction_rule",
            TargetId = rule.RestrictionRuleId,
            CreatedAt = utcNow,
            LifecycleStatus = "scheduled",
            TargetAudiences = ["customer", "supporter", "staff"],
            RecipientScope = "all",
            ScheduledAt = utcNow,
            DeliveryAttempts = 0
        });
        db.CredibilityRestrictionRuleHistories.Add(new CredibilityRestrictionRuleHistory
        {
            HistoryId = Guid.CreateVersion7(),
            RestrictionRuleId = rule.RestrictionRuleId,
            UpdatedByStaffId = staffId,
            PreviousVersion = previousVersion,
            NewVersion = rule.Version,
            OldValues = JsonSerializer.Serialize(oldValues, AuditJson),
            NewValues = JsonSerializer.Serialize(Snapshot(rule), AuditJson),
            CreatedAt = utcNow,
            NotificationId = notificationId
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(CredibilityAccessRuleUpdateOutcome.Updated, rule, notificationId);
    }

    public async Task<FeatureUsageStatus> GetUsageAsync(Guid userId, string featureCode, int windowMinutes,
        DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var cutoff = utcNow.AddMinutes(-windowMinutes);
        var events = await db.FeatureUsageEvents.AsNoTracking()
            .Where(item => item.UserId == userId && item.FeatureCode == featureCode
                && (item.Status == "completed" && item.OccurredAt >= cutoff
                    || item.Status == "reserved" && item.ReservationExpiresAt > utcNow))
            .Select(item => new { item.Status, item.OccurredAt, item.ReservationExpiresAt })
            .ToListAsync(cancellationToken);
        return new(events.Count, ResetAt(events.Select(item =>
            item.Status == "completed" ? item.OccurredAt!.Value.AddMinutes(windowMinutes) : item.ReservationExpiresAt)));
    }

    public async Task<FeatureUsageReservationResult> ReserveUsageAsync(
        Guid userId,
        string featureCode,
        string requestId,
        int maxUsage,
        int windowMinutes,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var lockKey = $"credibility-usage:{userId:N}:{featureCode}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", cancellationToken);

        var existing = await db.FeatureUsageEvents.FirstOrDefaultAsync(item =>
            item.UserId == userId && item.FeatureCode == featureCode && item.RequestId == requestId,
            cancellationToken);
        var status = await GetUsageAsync(userId, featureCode, windowMinutes, utcNow, cancellationToken);
        if (existing?.Status == "completed")
        {
            await transaction.CommitAsync(cancellationToken);
            return new(FeatureUsageReservationOutcome.AlreadyCompleted, existing.UsageEventId,
                status.Used, status.ResetAt);
        }
        if (existing?.Status == "reserved" && existing.ReservationExpiresAt > utcNow)
        {
            await transaction.CommitAsync(cancellationToken);
            return new(FeatureUsageReservationOutcome.AlreadyReserved, existing.UsageEventId,
                status.Used, status.ResetAt);
        }

        if (status.Used >= maxUsage)
        {
            await transaction.CommitAsync(cancellationToken);
            return new(FeatureUsageReservationOutcome.LimitExceeded, null, status.Used, status.ResetAt);
        }

        if (existing is null)
        {
            existing = new FeatureUsageEvent
            {
                UsageEventId = Guid.CreateVersion7(),
                UserId = userId,
                FeatureCode = featureCode,
                RequestId = requestId,
                CreatedAt = utcNow
            };
            db.FeatureUsageEvents.Add(existing);
        }
        existing.Status = "reserved";
        existing.OccurredAt = null;
        existing.ReservationExpiresAt = utcNow.AddMinutes(2);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(FeatureUsageReservationOutcome.Reserved, existing.UsageEventId, status.Used + 1,
            status.ResetAt ?? existing.ReservationExpiresAt);
    }

    public async Task CompleteUsageAsync(Guid userId, string featureCode, string requestId, DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var item = await db.FeatureUsageEvents.FirstOrDefaultAsync(value => value.UserId == userId
            && value.FeatureCode == featureCode && value.RequestId == requestId, cancellationToken);
        if (item is null || item.Status == "completed") return;
        item.Status = "completed";
        item.OccurredAt = utcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReleaseUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default)
    {
        var item = await db.FeatureUsageEvents.FirstOrDefaultAsync(value => value.UserId == userId
            && value.FeatureCode == featureCode && value.RequestId == requestId && value.Status == "reserved",
            cancellationToken);
        if (item is null) return;
        db.FeatureUsageEvents.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CleanupUsageAsync(DateTime completedBefore, DateTime expiredReservationBefore,
        CancellationToken cancellationToken = default) =>
        db.FeatureUsageEvents.Where(item =>
                item.Status == "completed" && item.OccurredAt < completedBefore
                || item.Status == "reserved" && item.ReservationExpiresAt < expiredReservationBefore)
            .ExecuteDeleteAsync(cancellationToken);

    private static object Snapshot(CredibilityRestrictionRule rule) => new
    {
        rule.RestrictionRuleId,
        rule.ActionCode,
        rule.MinScore,
        rule.MaxScore,
        rule.AccessType,
        rule.MaxUsage,
        rule.WindowMinutes,
        rule.IsActive,
        rule.EffectiveFrom,
        rule.Description,
        rule.Version
    };

    private static DateTime? ResetAt(IEnumerable<DateTime> values)
    {
        var ordered = values.OrderBy(value => value).ToArray();
        return ordered.Length == 0 ? null : ordered[0];
    }

    private static CredibilityRestrictionRule FromSnapshot(
        RuleSnapshot snapshot, CredibilityRestrictionRule current) => new()
    {
        RestrictionRuleId = snapshot.RestrictionRuleId,
        RestrictionName = current.RestrictionName,
        MinScore = snapshot.MinScore,
        MaxScore = snapshot.MaxScore,
        ActionCode = snapshot.ActionCode,
        AccessType = snapshot.AccessType,
        MaxUsage = snapshot.MaxUsage,
        WindowMinutes = snapshot.WindowMinutes,
        Description = snapshot.Description,
        IsActive = snapshot.IsActive,
        EffectiveFrom = snapshot.EffectiveFrom,
        CreatedAt = current.CreatedAt,
        UpdatedByStaffId = current.UpdatedByStaffId,
        UpdatedAt = current.UpdatedAt,
        Version = snapshot.Version
    };

    private sealed record RuleSnapshot(
        Guid RestrictionRuleId,
        string ActionCode,
        int MinScore,
        int MaxScore,
        string AccessType,
        int? MaxUsage,
        int? WindowMinutes,
        bool IsActive,
        DateTime EffectiveFrom,
        string Description,
        int Version);
}
