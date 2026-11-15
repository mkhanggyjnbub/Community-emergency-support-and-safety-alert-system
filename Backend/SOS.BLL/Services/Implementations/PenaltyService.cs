using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.DTOs.Penalties;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class PenaltyService : IPenaltyService
{
    private readonly IPenaltyRepository _repository;
    private readonly ICredibilitySupportRealtimePublisher? _realtimePublisher;
    private readonly ILogger<PenaltyService>? _logger;

    public PenaltyService(
        IPenaltyRepository repository,
        ICredibilitySupportRealtimePublisher? realtimePublisher = null,
        ILogger<PenaltyService>? logger = null)
    {
        _repository = repository;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    public async Task<PenaltyListDto> GetAsync(
        PenaltyQueryDto query,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var audience = NormalizeAudience(query.Audience);
        if (query.BehaviorId == Guid.Empty)
        {
            throw new ArgumentException("BehaviorId cannot be empty.");
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            search,
            query.BehaviorId,
            audience,
            includeInactive ? query.IsActive : true,
            pageNumber,
            pageSize,
            cancellationToken);

        return new PenaltyListDto(
            totalCount,
            pageNumber,
            pageSize,
            (int)Math.Ceiling((double)totalCount / pageSize),
            items.Select(Map).ToList());
    }

    public async Task<PenaltyDto> GetByIdAsync(
        Guid penaltyId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(penaltyId, nameof(penaltyId));
        var penalty = await _repository.GetByIdAsync(penaltyId, cancellationToken: cancellationToken);
        return penalty is null || (!includeInactive && !penalty.IsActive)
            ? throw new KeyNotFoundException($"Penalty with ID '{penaltyId}' was not found.")
            : Map(penalty);
    }

    public async Task<PenaltyDto> CreateAsync(
        CreatePenaltyDto request,
        Guid createdByStaffId,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(createdByStaffId, nameof(createdByStaffId));
        var values = await ValidateAsync(
            request.BehaviorId,
            request.PenaltyName,
            request.CredibilityDeduction,
            request.SupportPointDeduction,
            request.SuspensionMinutes,
            request.IsPermanentSuspension,
            cancellationToken);
        var now = DateTime.UtcNow;
        var penalty = new Penalty
        {
            PenaltyId = Guid.NewGuid(),
            BehaviorId = values.BehaviorId,
            PenaltyName = values.Name,
            CredibilityDeduction = values.CredibilityDeduction,
            SupportPointDeduction = values.SupportPointDeduction,
            SuspensionMinutes = values.SuspensionMinutes,
            IsPermanentSuspension = values.IsPermanentSuspension,
            IsActive = request.IsActive,
            CreatedByStaffId = createdByStaffId,
            UpdatedAt = now
        };

        await _repository.AddAsync(penalty, cancellationToken);
        await _repository.SaveWithExclusiveActivationAsync(penalty, cancellationToken);
        var created = await GetByIdAsync(penalty.PenaltyId, includeInactive: true, cancellationToken);
        await PublishCatalogChangedAsync(created, "created", cancellationToken);
        return created;
    }

    public async Task<PenaltyDto> UpdateAsync(
        Guid penaltyId,
        UpdatePenaltyDto request,
        Guid updatedByStaffId,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(penaltyId, nameof(penaltyId));
        EnsureValidId(updatedByStaffId, nameof(updatedByStaffId));
        var values = await ValidateAsync(
            request.BehaviorId,
            request.PenaltyName,
            request.CredibilityDeduction,
            request.SupportPointDeduction,
            request.SuspensionMinutes,
            request.IsPermanentSuspension,
            cancellationToken);
        var penalty = await _repository.GetByIdAsync(
            penaltyId,
            asTracking: true,
            cancellationToken);
        if (penalty is null)
        {
            throw new KeyNotFoundException($"Penalty with ID '{penaltyId}' was not found.");
        }

        var configurationChanged = penalty.BehaviorId != values.BehaviorId ||
                                   penalty.PenaltyName != values.Name ||
                                   penalty.CredibilityDeduction != values.CredibilityDeduction ||
                                   penalty.SupportPointDeduction != values.SupportPointDeduction ||
                                   penalty.SuspensionMinutes != values.SuspensionMinutes ||
                                   penalty.IsPermanentSuspension != values.IsPermanentSuspension;
        var now = DateTime.UtcNow;

        if (configurationChanged &&
            await _repository.HasViolationRecordsAsync(penaltyId, cancellationToken))
        {
            // Once a penalty is referenced by a violation record, keep that version immutable.
            // A changed configuration becomes a new version while the old version is retained.
            // SaveWithExclusiveActivationAsync deactivates the old active version atomically
            // only when the replacement itself is active.
            var replacement = new Penalty
            {
                PenaltyId = Guid.NewGuid(),
                BehaviorId = values.BehaviorId,
                PenaltyName = values.Name,
                CredibilityDeduction = values.CredibilityDeduction,
                SupportPointDeduction = values.SupportPointDeduction,
                SuspensionMinutes = values.SuspensionMinutes,
                IsPermanentSuspension = values.IsPermanentSuspension,
                IsActive = request.IsActive,
                CreatedByStaffId = updatedByStaffId,
                UpdatedAt = now
            };
            await _repository.AddAsync(replacement, cancellationToken);
            await _repository.SaveWithExclusiveActivationAsync(replacement, cancellationToken);
            var replaced = await GetByIdAsync(replacement.PenaltyId, includeInactive: true, cancellationToken);
            await PublishCatalogChangedAsync(replaced, "versioned", cancellationToken);
            return replaced;
        }

        penalty.BehaviorId = values.BehaviorId;
        penalty.PenaltyName = values.Name;
        penalty.CredibilityDeduction = values.CredibilityDeduction;
        penalty.SupportPointDeduction = values.SupportPointDeduction;
        penalty.SuspensionMinutes = values.SuspensionMinutes;
        penalty.IsPermanentSuspension = values.IsPermanentSuspension;
        penalty.IsActive = request.IsActive;
        penalty.UpdatedAt = now;

        await _repository.SaveWithExclusiveActivationAsync(penalty, cancellationToken);
        var updated = await GetByIdAsync(penaltyId, includeInactive: true, cancellationToken);
        await PublishCatalogChangedAsync(updated, "updated", cancellationToken);
        return updated;
    }

    public async Task<DeletePenaltyResultDto> DeleteAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(penaltyId, nameof(penaltyId));
        var existing = await GetByIdAsync(penaltyId, includeInactive: true, cancellationToken);
        var outcome = await _repository.DeleteOrDeactivateAsync(
            penaltyId,
            DateTime.UtcNow,
            cancellationToken);
        if (outcome == PenaltyDeleteOutcome.NotFound)
        {
            throw new KeyNotFoundException($"Penalty with ID '{penaltyId}' was not found.");
        }

        await PublishCatalogChangedAsync(
            existing,
            outcome == PenaltyDeleteOutcome.Deleted ? "deleted" : "deactivated",
            cancellationToken);

        return outcome == PenaltyDeleteOutcome.Deleted
            ? new DeletePenaltyResultDto(
                penaltyId,
                "deleted",
                "Penalty deleted successfully.")
            : new DeletePenaltyResultDto(
                penaltyId,
                "deactivated",
                "The penalty is used by violation history and was deactivated instead.");
    }

    private async Task<(Guid BehaviorId, string Name, int CredibilityDeduction, int SupportPointDeduction, int SuspensionMinutes, bool IsPermanentSuspension)> ValidateAsync(
        Guid behaviorId,
        string? name,
        int credibilityDeduction,
        int supportPointDeduction,
        int suspensionMinutes,
        bool isPermanentSuspension,
        CancellationToken cancellationToken)
    {
        EnsureValidId(behaviorId, nameof(behaviorId));
        var normalizedName = (name ?? string.Empty).Trim();
        if (normalizedName.Length is < 2 or > 150)
        {
            throw new ArgumentException("PenaltyName must be between 2 and 150 characters.");
        }

        if (credibilityDeduction is < 0 or > 100)
        {
            throw new ArgumentException("CredibilityDeduction must be between 0 and 100.");
        }

        if (supportPointDeduction < 0)
        {
            throw new ArgumentException("SupportPointDeduction cannot be negative.");
        }

        if (suspensionMinutes < 0)
        {
            throw new ArgumentException("SuspensionMinutes cannot be negative.");
        }

        if (isPermanentSuspension && suspensionMinutes != 0)
        {
            throw new ArgumentException("SuspensionMinutes must be 0 for a permanent suspension.");
        }

        var behavior = await _repository.GetBehaviorAsync(behaviorId, cancellationToken)
            ?? throw new ArgumentException("BehaviorId must reference an existing violation behavior.");
        if (string.Equals(behavior.TargetActorType, "CUSTOMER", StringComparison.OrdinalIgnoreCase) &&
            supportPointDeduction > 0)
        {
            throw new ArgumentException("Customer penalties cannot deduct Support Points.");
        }

        if (credibilityDeduction == 0 && supportPointDeduction == 0 && suspensionMinutes == 0 && !isPermanentSuspension)
        {
            throw new ArgumentException("A penalty must define at least one consequence.");
        }
        ValidateSeverityConsequences(
            behavior.Severity,
            credibilityDeduction,
            supportPointDeduction,
            suspensionMinutes,
            isPermanentSuspension);

        return (behaviorId, normalizedName, credibilityDeduction, supportPointDeduction, suspensionMinutes, isPermanentSuspension);
    }

    private static void ValidateSeverityConsequences(
        string severity,
        int credibilityDeduction,
        int supportPointDeduction,
        int suspensionMinutes,
        bool isPermanentSuspension)
    {
        var normalized = severity.Trim().ToLowerInvariant();
        var hasSupportPointConsequence = supportPointDeduction > 0;
        var valid = normalized switch
        {
            "low" => credibilityDeduction <= 10 && suspensionMinutes <= 1440 && !isPermanentSuspension,
            "medium" => credibilityDeduction <= 25 &&
                        (credibilityDeduction >= 5 || hasSupportPointConsequence) &&
                        suspensionMinutes <= 4320 && !isPermanentSuspension,
            "high" => credibilityDeduction <= 50 &&
                      (credibilityDeduction >= 20 || hasSupportPointConsequence) &&
                      suspensionMinutes <= 20160 && !isPermanentSuspension,
            "critical" => credibilityDeduction <= 100 &&
                          (credibilityDeduction >= 40 || hasSupportPointConsequence || isPermanentSuspension),
            _ => false
        };

        if (!valid)
        {
            throw new ArgumentException(
                $"The configured deduction or suspension is not appropriate for '{normalized}' severity.");
        }
    }

    private static void EnsureValidId(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException($"{parameterName} cannot be empty.");
        }
    }

    private static string? NormalizeAudience(string? audience)
    {
        if (string.IsNullOrWhiteSpace(audience)) return null;
        var normalized = audience.Trim().ToLowerInvariant();
        if (normalized is not ("customer" or "supporter" or "general"))
        {
            throw new ArgumentException("Audience must be customer, supporter, or general.");
        }
        return normalized;
    }

    private static PenaltyDto Map(Penalty penalty) => new(
        penalty.PenaltyId,
        penalty.BehaviorId,
        penalty.Behavior.BehaviorCode,
        penalty.Behavior.BehaviorName,
        penalty.Behavior.TargetActorType,
        penalty.PenaltyName,
        penalty.CredibilityDeduction,
        penalty.SupportPointDeduction,
        penalty.SuspensionMinutes,
        penalty.IsPermanentSuspension,
        penalty.IsActive,
        penalty.CreatedByStaffId,
        penalty.UpdatedAt);

    private Task PublishCatalogChangedAsync(
        PenaltyDto penalty,
        string operation,
        CancellationToken cancellationToken)
    {
        if (_realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => _realtimePublisher.PublishPenaltyCatalogChangedAsync(
                new CatalogChangedDto(
                    Guid.NewGuid(), penalty.PenaltyId, penalty.BehaviorId,
                    operation, penalty.TargetActorType, DateTime.UtcNow),
                cancellationToken),
            _logger,
            CredibilityRealtimeConstants.PenaltyCatalogChangedEvent,
            penalty.PenaltyId,
            cancellationToken);
    }
}
