using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class CredibilityAccessService(
    ICredibilityRepository credibilityRepository,
    CredibilityAccessPolicy accessPolicy) : ICredibilityAccessService
{
    public async Task<CredibilityAccessDecision> CheckAsync(
        Guid userId,
        string featureCode,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        EnsureFeatureAppliesToUser(user, featureCode);
        return Evaluate(user, featureCode);
    }

    public async Task EnsureAllowedAsync(
        Guid userId,
        string featureCode,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        EnsureFeatureAppliesToUser(user, featureCode);
        var isSuspended = IsSuspended(user);
        accessPolicy.EnsureAllowed(
            featureCode,
            user.CredibilityScore,
            isSuspended,
            string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IReadOnlyList<CredibilityAccessDecision>> GetCurrentAccessAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        return CredibilityFeatureCodes.GetRestrictionAwareForActorType(user.UserType)
            .Select(featureCode => Evaluate(user, featureCode))
            .ToArray();
    }

    public async Task<CredibilityAccessStatusDto> GetAccessStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        var decisions = CredibilityFeatureCodes.GetRestrictionAwareForActorType(user.UserType)
            .Select(featureCode => Evaluate(user, featureCode))
            .ToArray();
        var level = CredibilityLevels.GetLevel(user.CredibilityScore);
        return new CredibilityAccessStatusDto(
            user.CredibilityScore,
            level.ToString(),
            CredibilityLevels.WarningMinimumScore,
            decisions.Select(decision => new CredibilityFeatureAccessDto(
                decision.FeatureCode,
                decision.AccessMode,
                decision.IsAllowed,
                decision.RequiredScore,
                decision.Message)).ToArray());
    }

    private async Task<AppUser> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID is required.", nameof(userId));
        }

        return await credibilityRepository.GetUserByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");
    }

    private CredibilityAccessDecision Evaluate(AppUser user, string featureCode)
    {
        var isSuspended = IsSuspended(user);
        var isActive = string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase);

        return accessPolicy.Evaluate(
            featureCode,
            user.CredibilityScore,
            isSuspended,
            isActive);
    }

    private static void EnsureFeatureAppliesToUser(AppUser user, string featureCode)
    {
        if (!CredibilityFeatureCodes.IsApplicableToActorType(featureCode, user.UserType))
        {
            throw new UnauthorizedAccessException(
                $"Feature '{featureCode}' is not available for {user.UserType} accounts.");
        }
    }

    private static bool IsSuspended(AppUser user) =>
        user.SuspensionIsPermanent
        || user.SuspendedUntil > DateTime.UtcNow
        || string.Equals(user.Status, "suspended", StringComparison.OrdinalIgnoreCase);
}
