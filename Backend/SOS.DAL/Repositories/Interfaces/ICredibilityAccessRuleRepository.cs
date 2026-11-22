using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface ICredibilityAccessRuleRepository
{
    Task<CredibilityRestrictionRule?> GetEffectiveAsync(string featureCode, int score, DateTime utcNow,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CredibilityRestrictionRule>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<CredibilityRestrictionRule?> GetByIdAsync(Guid ruleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CredibilityRestrictionRuleHistory>> GetHistoryAsync(Guid ruleId,
        CancellationToken cancellationToken = default);
    Task<CredibilityAccessRuleUpdateResult> UpdateAsync(Guid ruleId, Guid staffId,
        CredibilityAccessRuleUpdate update, DateTime utcNow, CancellationToken cancellationToken = default);
    Task<FeatureUsageStatus> GetUsageAsync(Guid userId, string featureCode, int windowMinutes, DateTime utcNow,
        CancellationToken cancellationToken = default);
    Task<FeatureUsageReservationResult> ReserveUsageAsync(Guid userId, string featureCode, string requestId,
        int maxUsage, int windowMinutes, DateTime utcNow, CancellationToken cancellationToken = default);
    Task CompleteUsageAsync(Guid userId, string featureCode, string requestId, DateTime utcNow,
        CancellationToken cancellationToken = default);
    Task ReleaseUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default);
    Task<int> CleanupUsageAsync(DateTime completedBefore, DateTime expiredReservationBefore,
        CancellationToken cancellationToken = default);
}
