using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class CredibilityAccessService(
    ICredibilityRepository credibilityRepository,
    CredibilityAccessPolicy accessPolicy,
    ICredibilityAccessRuleRepository? ruleRepository = null,
    TimeProvider? timeProvider = null) : ICredibilityAccessService
{
    private DateTime UtcNow => (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;

    public async Task<CredibilityAccessDecision> CheckAsync(Guid userId, string featureCode,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        EnsureFeatureAppliesToUser(user, featureCode);
        return await EvaluateAsync(user, featureCode, cancellationToken);
    }

    public async Task EnsureAllowedAsync(Guid userId, string featureCode,
        CancellationToken cancellationToken = default)
    {
        var decision = await CheckAsync(userId, featureCode, cancellationToken);
        CredibilityAccessPolicy.EnsureAllowed(decision,
            decision.Message.Contains("suspended", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IReadOnlyList<CredibilityAccessDecision>> GetCurrentAccessAsync(Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        var decisions = new List<CredibilityAccessDecision>();
        foreach (var featureCode in CredibilityFeatureCodes.GetRestrictionAwareForActorType(user.UserType))
            decisions.Add(await EvaluateAsync(user, featureCode, cancellationToken));
        return decisions;
    }

    public async Task<CredibilityAccessStatusDto> GetAccessStatusAsync(Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await GetCurrentUserAsync(userId, cancellationToken);
        var decisions = new List<CredibilityAccessDecision>();
        foreach (var featureCode in CredibilityFeatureCodes.GetRestrictionAwareForActorType(user.UserType))
            decisions.Add(await EvaluateAsync(user, featureCode, cancellationToken));
        return new CredibilityAccessStatusDto(
            user.CredibilityScore,
            CredibilityLevels.GetLevel(user.CredibilityScore).ToString(),
            CredibilityLevels.FullAccessMinimumScore,
            decisions.Select(decision => new CredibilityFeatureAccessDto(
                decision.FeatureCode, decision.AccessMode, decision.IsAllowed, decision.RequiredScore,
                decision.Message, decision.MaxUsage, decision.WindowMinutes, decision.RemainingUsage,
                decision.ResetAt, decision.RequiresReview)).ToArray());
    }

    public async Task<CredibilityAccessLease> CheckAndReserveUsageAsync(Guid userId, string featureCode,
        string requestId, CancellationToken cancellationToken = default)
    {
        var normalizedRequest = NormalizeRequestId(requestId);
        var decision = await CheckAsync(userId, featureCode, cancellationToken);
        CredibilityAccessPolicy.EnsureAllowed(decision,
            decision.Message.Contains("suspended", StringComparison.OrdinalIgnoreCase));
        if (decision.AccessMode is not (CredibilityAccessModes.Limit or CredibilityAccessModes.LimitReview)
            || decision.MaxUsage is null || decision.WindowMinutes is null || ruleRepository is null)
            return new(decision, null, false);

        var reservation = await ruleRepository.ReserveUsageAsync(userId, decision.FeatureCode,
            normalizedRequest, decision.MaxUsage.Value, decision.WindowMinutes.Value, UtcNow, cancellationToken);
        if (reservation.Outcome == FeatureUsageReservationOutcome.LimitExceeded)
        {
            var denied = decision with
            {
                IsAllowed = false,
                RemainingUsage = 0,
                ResetAt = reservation.ResetAt,
                Message = $"The credibility quota for {decision.FeatureCode} has been reached."
            };
            throw new CredibilityQuotaExceededException(denied);
        }

        return new(decision with
        {
            RemainingUsage = Math.Max(0, decision.MaxUsage.Value - reservation.Used),
            ResetAt = reservation.ResetAt
        }, normalizedRequest, reservation.Outcome != FeatureUsageReservationOutcome.AlreadyCompleted);
    }

    public Task CompleteUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default) => ruleRepository is null
        ? Task.CompletedTask
        : ruleRepository.CompleteUsageAsync(userId, CredibilityFeatureCodes.Normalize(featureCode),
            NormalizeRequestId(requestId), UtcNow, cancellationToken);

    public Task ReleaseUsageAsync(Guid userId, string featureCode, string requestId,
        CancellationToken cancellationToken = default) => ruleRepository is null
        ? Task.CompletedTask
        : ruleRepository.ReleaseUsageAsync(userId, CredibilityFeatureCodes.Normalize(featureCode),
            NormalizeRequestId(requestId), cancellationToken);

    private async Task<CredibilityAccessDecision> EvaluateAsync(AppUser user, string featureCode,
        CancellationToken cancellationToken)
    {
        var code = CredibilityFeatureCodes.Normalize(featureCode);
        var now = UtcNow;
        var suspended = AccountSuspensionState.IsSuspended(user, now);
        var active = AccountSuspensionState.IsActive(user, now);
        if (ruleRepository is null || CredibilityFeatureCodes.IsSafetyFloor(code))
            return accessPolicy.Evaluate(code, user.CredibilityScore, suspended, active);

        CredibilityRestrictionRule? rule;
        try
        {
            rule = await ruleRepository.GetEffectiveAsync(code, user.CredibilityScore, now, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The built-in matrix mirrors the seeded policy and is the safe
            // transition path while the rule store is unavailable.
            return accessPolicy.Evaluate(code, user.CredibilityScore, suspended, active);
        }
        if (rule is null)
            return await EvaluateFallbackAsync(user, code, suspended, active, now, cancellationToken);

        var accessType = rule.AccessType.Trim().ToUpperInvariant();
        if (!CredibilityAccessModes.All.Contains(accessType))
            return await EvaluateFallbackAsync(user, code, suspended, active, now, cancellationToken);

        var limited = accessType is CredibilityAccessModes.Limit or CredibilityAccessModes.LimitReview;
        if (limited && (rule.MaxUsage is not > 0 || rule.WindowMinutes is not > 0))
            return await EvaluateFallbackAsync(user, code, suspended, active, now, cancellationToken);

        int? remaining = null;
        DateTime? resetAt = null;
        if (limited)
        {
            var usage = await ruleRepository.GetUsageAsync(user.AppUserId, code, rule.WindowMinutes.Value,
                now, cancellationToken);
            remaining = Math.Max(0, rule.MaxUsage.Value - usage.Used);
            resetAt = usage.ResetAt;
        }
        var maximum = limited ? rule.MaxUsage : null;
        var window = limited ? rule.WindowMinutes : null;
        return accessPolicy.EvaluateRule(code, user.CredibilityScore, accessType, maximum,
            remaining, resetAt, rule.RestrictionRuleId, rule.Version, suspended, active) with
            { WindowMinutes = window };
    }

    private async Task<CredibilityAccessDecision> EvaluateFallbackAsync(
        AppUser user,
        string featureCode,
        bool suspended,
        bool active,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var fallback = accessPolicy.Evaluate(featureCode, user.CredibilityScore, suspended, active);
        if (ruleRepository is null
            || fallback.AccessMode is not (CredibilityAccessModes.Limit or CredibilityAccessModes.LimitReview)
            || fallback.MaxUsage is not > 0
            || fallback.WindowMinutes is not > 0)
            return fallback;

        var usage = await ruleRepository.GetUsageAsync(user.AppUserId, featureCode,
            fallback.WindowMinutes.Value, utcNow, cancellationToken);
        return fallback with
        {
            RemainingUsage = Math.Max(0, fallback.MaxUsage.Value - usage.Used),
            ResetAt = usage.ResetAt
        };
    }

    private async Task<AppUser> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty) throw new ArgumentException("User ID is required.", nameof(userId));
        return await credibilityRepository.GetUserByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");
    }

    private static void EnsureFeatureAppliesToUser(AppUser user, string featureCode)
    {
        if (!CredibilityFeatureCodes.IsApplicableToActorType(featureCode, user.UserType))
            throw new UnauthorizedAccessException(
                $"Feature '{featureCode}' is not available for {user.UserType} accounts.");
    }

    private static string NormalizeRequestId(string requestId)
    {
        var value = requestId?.Trim() ?? string.Empty;
        if (value.Length is < 8 or > 200)
            throw new ArgumentException("A request id between 8 and 200 characters is required.", nameof(requestId));
        return value;
    }
}
