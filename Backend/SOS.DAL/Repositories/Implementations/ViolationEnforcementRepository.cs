using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.DAL.Repositories.Implementations;

public sealed class ViolationEnforcementRepository : IViolationEnforcementRepository
{
    private readonly SosDbContext _dbContext;

    public ViolationEnforcementRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Penalty?> GetActivePenaltyAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Penalties
            .AsNoTracking()
            .Include(item => item.Behavior)
            .FirstOrDefaultAsync(
                item => item.PenaltyId == penaltyId && item.IsActive && item.Behavior.IsActive,
                cancellationToken);
    }

    public async Task<Penalty?> GetActivePenaltyByBehaviorCodeAsync(
        string behaviorCode,
        CancellationToken cancellationToken = default)
    {
        var matches = await _dbContext.Penalties
            .AsNoTracking()
            .Include(item => item.Behavior)
            .Where(item => item.IsActive &&
                           item.Behavior.IsActive &&
                           item.Behavior.BehaviorCode == behaviorCode)
            .Take(2)
            .ToListAsync(cancellationToken);

        return matches.Count switch
        {
            0 => null,
            1 => matches[0],
            _ => throw new InvalidOperationException(
                $"Behavior '{behaviorCode}' has multiple active penalties.")
        };
    }

    public async Task<(ViolationRecord Record, AppUser User)> ApplyAsync(
        Guid? handledByStaffId,
        Guid userId,
        Guid penaltyId,
        Guid expectedBehaviorId,
        Guid? sourceReportId,
        string reason,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({idempotencyKey}, 0))",
                cancellationToken);
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({userId.ToString()}, 0))",
                cancellationToken);
            if (await _dbContext.CredibilityHistories.AnyAsync(
                    item => item.IdempotencyKey == idempotencyKey,
                    cancellationToken))
            {
                throw new InvalidOperationException("This violation has already been applied.");
            }

            var penalty = await _dbContext.Penalties
                .Include(item => item.Behavior)
                .FirstOrDefaultAsync(
                    item => item.PenaltyId == penaltyId &&
                            item.BehaviorId == expectedBehaviorId &&
                            item.IsActive &&
                            item.Behavior.IsActive,
                    cancellationToken)
                ?? throw new KeyNotFoundException(
                    $"Active penalty with ID '{penaltyId}' was not found for behavior '{expectedBehaviorId}'.");

            if (penalty.BehaviorId != penalty.Behavior.BehaviorId)
            {
                throw new InvalidOperationException(
                    "The selected penalty does not belong to its configured violation behavior.");
            }

            var user = await _dbContext.AppUsers
                .FirstOrDefaultAsync(item => item.AppUserId == userId, cancellationToken)
                ?? throw new KeyNotFoundException($"User with ID '{userId}' was not found.");

            ValidateTargetActor(penalty.Behavior, user);

            if (sourceReportId.HasValue && !await _dbContext.Reports.AnyAsync(
                    item => item.ReportId == sourceReportId.Value,
                    cancellationToken))
            {
                throw new KeyNotFoundException($"Report with ID '{sourceReportId.Value}' was not found.");
            }

            var now = DateTime.UtcNow;
            var appliedCredibilityDeduction = CalculateAppliedDeduction(
                penalty.CredibilityDeduction,
                user.CredibilityScore);
            var appliedSupportPointDeduction = 0;
            SupporterPerformance? supporterPerformance = null;

            if (penalty.SupportPointDeduction > 0 && IsSupporter(user))
            {
                supporterPerformance = await _dbContext.SupporterPerformances
                    .FirstOrDefaultAsync(
                        item => item.SupporterUserId == userId,
                        cancellationToken)
                    ?? throw new InvalidOperationException(
                        $"Supporter performance for user '{userId}' was not found.");

                appliedSupportPointDeduction = CalculateAppliedDeduction(
                    penalty.SupportPointDeduction,
                    supporterPerformance.CurrentSupportPoints);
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
            await _dbContext.ViolationRecords.AddAsync(record, cancellationToken);

            if (appliedCredibilityDeduction > 0)
            {
                user.CredibilityScore -= appliedCredibilityDeduction;
            }

            // Keep one credibility history row as the idempotency anchor even for
            // support-point-only or suspension-only penalties.
            await _dbContext.CredibilityHistories.AddAsync(new CredibilityHistory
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
                await _dbContext.SupportPointHistories.AddAsync(new SupportPointHistory
                {
                    SupportPointHistoryId = Guid.NewGuid(),
                    SupporterUserId = userId,
                    ViolationRecordId = record.ViolationRecordId,
                    PointDelta = -appliedSupportPointDeduction,
                    BalanceAfter = supporterPerformance.CurrentSupportPoints,
                    EventType = "violation_penalty",
                    Reason = reason,
                    PerformedByStaffId = handledByStaffId,
                    IdempotencyKey = $"violation:{record.ViolationRecordId}:support-point",
                    CreatedAt = now
                }, cancellationToken);
            }

            user.UpdatedAt = now;

            if (penalty.IsPermanentSuspension)
            {
                user.Status = "suspended";
                user.SuspensionIsPermanent = true;
                user.SuspendedUntil = null;
            }
            else if (penalty.SuspensionMinutes > 0)
            {
                var newSuspensionEnd = now.AddMinutes(penalty.SuspensionMinutes);
                user.Status = "suspended";
                user.SuspensionIsPermanent = false;
                user.SuspendedUntil = user.SuspendedUntil is { } currentEnd && currentEnd > newSuspensionEnd
                    ? currentEnd
                    : newSuspensionEnd;
            }

            if (penalty.IsPermanentSuspension || penalty.SuspensionMinutes > 0)
            {
                var activeDevices = await _dbContext.LoginDevices
                    .Where(item => item.AppUserId == userId && item.RevokedAt == null)
                    .ToListAsync(cancellationToken);
                foreach (var device in activeDevices)
                {
                    device.RevokedAt = now;
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (record, user);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    internal static void ValidateTargetActor(ViolationBehavior behavior, AppUser user)
    {
        var targetActorType = behavior.TargetActorType?.Trim().ToUpperInvariant();
        if (targetActorType == "GENERAL")
        {
            return;
        }

        var userActorType = user.UserType?.Trim().ToUpperInvariant();
        if (targetActorType is not ("CUSTOMER" or "SUPPORTER"))
        {
            throw new InvalidOperationException(
                $"Violation behavior '{behavior.BehaviorCode}' has an unsupported target actor type.");
        }

        if (!string.Equals(targetActorType, userActorType, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Violation behavior '{behavior.BehaviorCode}' applies to {targetActorType} accounts, not {userActorType ?? "UNKNOWN"} accounts.");
        }
    }

    internal static int CalculateAppliedDeduction(int configuredDeduction, int currentBalance) =>
        Math.Min(configuredDeduction, currentBalance);

    private static bool IsSupporter(AppUser user) =>
        string.Equals(user.UserType?.Trim(), "Supporter", StringComparison.OrdinalIgnoreCase);
}
