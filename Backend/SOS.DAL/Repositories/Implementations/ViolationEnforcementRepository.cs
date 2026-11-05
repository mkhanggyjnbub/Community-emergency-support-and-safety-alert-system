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
            if (await _dbContext.CredibilityHistories.AnyAsync(
                    item => item.IdempotencyKey == idempotencyKey,
                    cancellationToken))
            {
                throw new InvalidOperationException("This violation has already been applied.");
            }

            var user = await _dbContext.AppUsers
                .FirstOrDefaultAsync(item => item.AppUserId == userId, cancellationToken)
                ?? throw new KeyNotFoundException($"User with ID '{userId}' was not found.");
            var penalty = await _dbContext.Penalties
                .Include(item => item.Behavior)
                .FirstOrDefaultAsync(
                    item => item.PenaltyId == penaltyId && item.IsActive && item.Behavior.IsActive,
                    cancellationToken)
                ?? throw new KeyNotFoundException($"Active penalty with ID '{penaltyId}' was not found.");

            if (sourceReportId.HasValue && !await _dbContext.Reports.AnyAsync(
                    item => item.ReportId == sourceReportId.Value,
                    cancellationToken))
            {
                throw new KeyNotFoundException($"Report with ID '{sourceReportId.Value}' was not found.");
            }

            var now = DateTime.UtcNow;
            var appliedDeduction = Math.Min(user.CredibilityScore, penalty.CredibilityDeduction);
            user.CredibilityScore -= appliedDeduction;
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

            var record = new ViolationRecord
            {
                ViolationRecordId = Guid.NewGuid(),
                UserId = userId,
                BehaviorId = penalty.BehaviorId,
                PenaltyId = penaltyId,
                SourceReportId = sourceReportId,
                HandledByStaffId = handledByStaffId,
                Status = "valid",
                AppliedCredibilityDeduction = appliedDeduction,
                AppliedSuspensionMinutes = penalty.SuspensionMinutes,
                AppliedPermanentSuspension = penalty.IsPermanentSuspension,
                Reason = reason,
                CreatedAt = now,
                ResolvedAt = now
            };
            await _dbContext.ViolationRecords.AddAsync(record, cancellationToken);
            await _dbContext.CredibilityHistories.AddAsync(new CredibilityHistory
            {
                HistoryId = Guid.NewGuid(),
                UserId = userId,
                ViolationRecordId = record.ViolationRecordId,
                PointDelta = -appliedDeduction,
                BalanceAfter = user.CredibilityScore,
                Reason = reason,
                IdempotencyKey = idempotencyKey,
                CreatedAt = now
            }, cancellationToken);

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
}
