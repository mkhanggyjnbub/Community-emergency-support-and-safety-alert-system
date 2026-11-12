using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Interfaces;

public interface IViolationEnforcementRepository
{
    Task<Penalty?> GetActivePenaltyAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default);

    Task<Penalty?> GetActivePenaltyByBehaviorCodeAsync(
        string behaviorCode,
        CancellationToken cancellationToken = default);

    Task<(ViolationRecord Record, AppUser User)> ApplyAsync(
        Guid? handledByStaffId,
        Guid userId,
        Guid penaltyId,
        Guid expectedBehaviorId,
        Guid? sourceReportId,
        string reason,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}
