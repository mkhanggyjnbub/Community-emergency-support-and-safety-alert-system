using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class CredibilityAccessRuleService(
    ICredibilityAccessRuleRepository rules,
    IStaffRepository staff,
    TimeProvider timeProvider) : ICredibilityAccessRuleService
{
    public async Task<IReadOnlyList<CredibilityAccessRuleDto>> GetAllAsync(Guid staffId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(staffId, cancellationToken);
        return (await rules.GetAllAsync(cancellationToken)).Select(Map).ToArray();
    }

    public async Task<CredibilityAccessRuleDto> GetByIdAsync(Guid ruleId, Guid staffId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(staffId, cancellationToken);
        return Map(await rules.GetByIdAsync(ruleId, cancellationToken)
            ?? throw new KeyNotFoundException("Credibility access rule was not found."));
    }

    public async Task<IReadOnlyList<CredibilityAccessRuleHistoryDto>> GetHistoryAsync(Guid ruleId, Guid staffId,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(staffId, cancellationToken);
        if (await rules.GetByIdAsync(ruleId, cancellationToken) is null)
            throw new KeyNotFoundException("Credibility access rule was not found.");
        return (await rules.GetHistoryAsync(ruleId, cancellationToken)).Select(item =>
            new CredibilityAccessRuleHistoryDto(item.HistoryId, item.PreviousVersion, item.NewVersion,
                item.OldValues, item.NewValues, item.UpdatedByStaffId, item.UpdatedByStaff.FullName,
                item.CreatedAt, item.NotificationId)).ToArray();
    }

    public async Task<UpdateCredibilityAccessRuleResponse> UpdateAsync(Guid ruleId, Guid staffId,
        UpdateCredibilityAccessRuleRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(staffId, cancellationToken);
        var current = await rules.GetByIdAsync(ruleId, cancellationToken)
            ?? throw new KeyNotFoundException("Credibility access rule was not found.");
        ValidateIdentity(current, request);
        var accessType = NormalizeAccessType(request.AccessType);
        ValidateQuota(accessType, request.MaxUsage, request.WindowMinutes);
        var description = (request.Description ?? current.Description).Trim();
        if (description.Length > 2000) throw new RequestValidationException("Description cannot exceed 2000 characters.");
        var effectiveFrom = request.EffectiveFrom.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(request.EffectiveFrom, DateTimeKind.Utc)
            : request.EffectiveFrom.ToUniversalTime();
        // datetime-local edits at whole-second precision. Preserve the stored value when only
        // database sub-second precision differs so an unrelated edit does not create a fake time change.
        if (Math.Abs((current.EffectiveFrom.ToUniversalTime() - effectiveFrom).TotalMilliseconds) < 1000)
            effectiveFrom = current.EffectiveFrom.ToUniversalTime();
        if (request.Version != current.Version)
            throw new ConflictException("The rule was changed by another administrator. Reload and try again.");
        if (SamePolicy(current, accessType, request.MaxUsage, request.WindowMinutes,
                request.IsActive, effectiveFrom, description))
            return new(Map(current), false, false, null);
        var title = PlainText(request.NotificationTitle, 3, 150, "Notification title");
        var content = PlainText(request.NotificationContent, 5, 2000, "Notification content");

        var result = await rules.UpdateAsync(ruleId, staffId,
            new CredibilityAccessRuleUpdate(accessType, request.MaxUsage, request.WindowMinutes,
                request.IsActive, effectiveFrom, description, request.Version, title, content),
            timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        return result.Outcome switch
        {
            CredibilityAccessRuleUpdateOutcome.NotFound =>
                throw new KeyNotFoundException("Credibility access rule was not found."),
            CredibilityAccessRuleUpdateOutcome.VersionConflict =>
                throw new ConflictException("The rule was changed by another administrator. Reload and try again."),
            CredibilityAccessRuleUpdateOutcome.NoChange =>
                new(Map(result.Rule!), false, false, null),
            _ => new(Map(result.Rule!), true, true, result.NotificationId)
        };
    }

    private async Task EnsureAdministratorAsync(Guid staffId, CancellationToken cancellationToken)
    {
        if (staffId == Guid.Empty) throw new UnauthorizedAccessException("A valid staff account is required.");
        var actor = await staff.FirstOrDefaultAsync(item => item.StaffId == staffId, cancellationToken);
        if (actor is null || !string.Equals(actor.Status, AuthConstants.ActiveStatus, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(actor.Position, "Administrator", StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Only an active Administrator can manage credibility access rules.");
    }

    private static void ValidateIdentity(CredibilityRestrictionRule current, UpdateCredibilityAccessRuleRequest request)
    {
        var feature = CredibilityFeatureCodes.Normalize(request.FeatureCode);
        if (CredibilityFeatureCodes.IsSafetyFloor(feature))
            throw new RequestValidationException("Essential safety and recovery features cannot be restricted.");
        if (!string.Equals(feature, current.ActionCode, StringComparison.Ordinal))
            throw new RequestValidationException("FeatureCode cannot be changed for an existing rule.");
        if (!string.Equals(request.CredibilityLevel?.Trim(), Level(current), StringComparison.OrdinalIgnoreCase))
            throw new RequestValidationException("CredibilityLevel does not match the rule score range.");
        if (request.Version <= 0) throw new RequestValidationException("A valid rule version is required.");
    }

    private static string NormalizeAccessType(string value)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CredibilityAccessModes.All.Contains(normalized))
            throw new RequestValidationException("AccessType must be ALLOW, LIMIT, REVIEW, LIMIT_REVIEW or BLOCK.");
        return normalized;
    }

    private static void ValidateQuota(string accessType, int? maximum, int? window)
    {
        var limited = accessType is CredibilityAccessModes.Limit or CredibilityAccessModes.LimitReview;
        if (limited && (maximum is null or <= 0 || window is null or <= 0))
            throw new RequestValidationException("LIMIT and LIMIT_REVIEW require positive MaxUsage and WindowMinutes.");
        if (!limited && (maximum is not null || window is not null))
            throw new RequestValidationException("Quota values are available only for LIMIT and LIMIT_REVIEW.");
        if (maximum > 10000 || window > 525600)
            throw new RequestValidationException("Quota values exceed the supported safety limits.");
    }

    private static string PlainText(string? value, int minimum, int maximum, string field)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length < minimum || normalized.Length > maximum)
            throw new RequestValidationException($"{field} must be between {minimum} and {maximum} characters.");
        if (normalized.Contains('<') || normalized.Contains('>') || normalized.Any(char.IsControl))
            throw new RequestValidationException($"{field} must contain plain text only.");
        return normalized;
    }

    private static string Level(CredibilityRestrictionRule rule) => rule.MinScore switch
    {
        >= 90 => "Excellent",
        >= 80 => "Good",
        >= 50 => "Warning",
        >= 20 => "Restricted",
        _ => "Critical"
    };

    private static bool SamePolicy(CredibilityRestrictionRule current, string accessType,
        int? maximum, int? window, bool active, DateTime effectiveFrom, string description) =>
        string.Equals(current.AccessType, accessType, StringComparison.Ordinal)
        && current.MaxUsage == maximum
        && current.WindowMinutes == window
        && current.IsActive == active
        && Math.Abs((current.EffectiveFrom.ToUniversalTime() - effectiveFrom).TotalMilliseconds) < 1
        && string.Equals(current.Description, description, StringComparison.Ordinal);

    private static CredibilityAccessRuleDto Map(CredibilityRestrictionRule rule) => new(
        rule.RestrictionRuleId, rule.ActionCode, Level(rule), rule.MinScore, rule.MaxScore,
        rule.AccessType, rule.MaxUsage, rule.WindowMinutes, rule.IsActive, rule.EffectiveFrom,
        rule.Description, rule.UpdatedByStaffId, rule.UpdatedAt, rule.Version);
}
