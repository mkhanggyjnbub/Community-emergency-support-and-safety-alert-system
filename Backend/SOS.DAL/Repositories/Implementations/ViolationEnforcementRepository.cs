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

            var record = await PenaltyApplication.ApplyAsync(_dbContext, user, penalty, handledByStaffId, sourceReportId, reason, idempotencyKey, DateTime.UtcNow, cancellationToken);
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
        Math.Min(Math.Max(configuredDeduction, 0), Math.Max(currentBalance, 0));

    private static bool IsSupporter(AppUser user) =>
        string.Equals(user.UserType?.Trim(), "Supporter", StringComparison.OrdinalIgnoreCase);
}
