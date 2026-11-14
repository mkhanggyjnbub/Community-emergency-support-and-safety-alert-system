using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.DTOs.ViolationBehaviors;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class ViolationBehaviorService : IViolationBehaviorService
{
    private static readonly HashSet<string> AllowedSeverities =
        new(StringComparer.OrdinalIgnoreCase) { "low", "medium", "high", "critical" };

    private static readonly HashSet<string> AllowedTargetActorTypes =
        new(StringComparer.OrdinalIgnoreCase) { "CUSTOMER", "SUPPORTER", "GENERAL" };

    private static readonly Regex BehaviorCodePattern =
        new("^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant);

    private readonly IViolationBehaviorRepository _repository;
    private readonly ICredibilitySupportRealtimePublisher? _realtimePublisher;
    private readonly ILogger<ViolationBehaviorService>? _logger;

    public ViolationBehaviorService(
        IViolationBehaviorRepository repository,
        ICredibilitySupportRealtimePublisher? realtimePublisher = null,
        ILogger<ViolationBehaviorService>? logger = null)
    {
        _repository = repository;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    public async Task<ViolationBehaviorListDto> GetAsync(
        ViolationBehaviorQueryDto query,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var pageNumber = Math.Max(1, query.PageNumber);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var severity = NormalizeOptionalSeverity(query.Severity);
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var audience = NormalizeAudience(query.Audience);

        var (items, totalCount) = await _repository.GetPagedAsync(
            search,
            severity,
            audience,
            includeInactive ? query.IsActive : true,
            pageNumber,
            pageSize,
            cancellationToken);

        return new ViolationBehaviorListDto(
            totalCount,
            pageNumber,
            pageSize,
            (int)Math.Ceiling((double)totalCount / pageSize),
            items.Select(Map).ToList());
    }

    public async Task<ViolationBehaviorDto> GetByIdAsync(
        Guid behaviorId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(behaviorId);
        var behavior = await _repository.GetByIdAsync(
            behaviorId,
            cancellationToken: cancellationToken);
        return behavior is null || (!includeInactive && !behavior.IsActive)
            ? throw new KeyNotFoundException($"Violation behavior with ID '{behaviorId}' was not found.")
            : Map(behavior);
    }

    public async Task<ViolationBehaviorDto> CreateAsync(
        CreateViolationBehaviorDto request,
        CancellationToken cancellationToken = default)
    {
        var values = Validate(
            request.BehaviorCode,
            request.BehaviorName,
            request.Description,
            request.Severity,
            request.TargetActorType);

        if (await _repository.CodeExistsAsync(values.Code, cancellationToken: cancellationToken))
        {
            throw new InvalidOperationException(
                $"Violation behavior code '{values.Code}' already exists.");
        }

        var behavior = new ViolationBehavior
        {
            BehaviorId = Guid.NewGuid(),
            BehaviorCode = values.Code,
            BehaviorName = values.Name,
            Description = values.Description,
            Severity = values.Severity,
            IsActive = request.IsActive,
            TargetActorType = values.TargetActorType,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(behavior, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        await PublishCatalogChangedAsync(behavior, "created", cancellationToken);
        return Map(behavior);
    }

    public async Task<ViolationBehaviorDto> UpdateAsync(
        Guid behaviorId,
        UpdateViolationBehaviorDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(behaviorId);
        var values = Validate(
            request.BehaviorCode,
            request.BehaviorName,
            request.Description,
            request.Severity,
            request.TargetActorType);

        var behavior = await _repository.GetByIdAsync(
            behaviorId,
            asTracking: true,
            cancellationToken);
        if (behavior is null)
        {
            throw new KeyNotFoundException($"Violation behavior with ID '{behaviorId}' was not found.");
        }

        if (await _repository.CodeExistsAsync(
                values.Code,
                behaviorId,
                cancellationToken))
        {
            throw new InvalidOperationException(
                $"Violation behavior code '{values.Code}' already exists.");
        }

        behavior.BehaviorCode = values.Code;
        behavior.BehaviorName = values.Name;
        behavior.Description = values.Description;
        behavior.Severity = values.Severity;
        behavior.IsActive = request.IsActive;
        behavior.TargetActorType = values.TargetActorType;
        behavior.UpdatedAt = DateTime.UtcNow;

        await _repository.SaveChangesAsync(cancellationToken);
        await PublishCatalogChangedAsync(behavior, "updated", cancellationToken);
        return Map(behavior);
    }

    public async Task<DeleteViolationBehaviorResultDto> DeleteAsync(
        Guid behaviorId,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(behaviorId);
        var existing = await _repository.GetByIdAsync(
            behaviorId,
            cancellationToken: cancellationToken);
        var outcome = await _repository.DeleteOrDeactivateAsync(
            behaviorId,
            DateTime.UtcNow,
            cancellationToken);
        if (outcome == ViolationBehaviorDeleteOutcome.NotFound)
        {
            throw new KeyNotFoundException($"Violation behavior with ID '{behaviorId}' was not found.");
        }

        await PublishCatalogChangedAsync(
            existing!,
            outcome == ViolationBehaviorDeleteOutcome.Deleted ? "deleted" : "deactivated",
            cancellationToken);

        return outcome == ViolationBehaviorDeleteOutcome.Deleted
            ? new DeleteViolationBehaviorResultDto(
                behaviorId,
                "deleted",
                "Violation behavior deleted successfully.")
            : new DeleteViolationBehaviorResultDto(
                behaviorId,
                "deactivated",
                "The violation behavior is referenced by system data and was deactivated instead.");
    }

    private static (string Code, string Name, string Description, string Severity, string TargetActorType) Validate(
        string? code,
        string? name,
        string? description,
        string? severity,
        string? targetActorType)
    {
        var submittedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        var normalizedName = (name ?? string.Empty).Trim();
        var normalizedDescription = (description ?? string.Empty).Trim();
        var normalizedSeverity = (severity ?? string.Empty).Trim().ToLowerInvariant();
        var normalizedTargetActorType = NormalizeTargetActorType(targetActorType);
        var normalizedCode = NormalizeBehaviorCode(submittedCode, normalizedTargetActorType);

        if (normalizedCode.Length is < 2 or > 100 || !BehaviorCodePattern.IsMatch(normalizedCode))
        {
            throw new ArgumentException(
                "BehaviorCode must contain 2-100 uppercase letters, numbers, or underscores and start with a letter.");
        }

        if (normalizedName.Length is < 2 or > 150)
        {
            throw new ArgumentException("BehaviorName must be between 2 and 150 characters.");
        }

        if (normalizedDescription.Length is < 1 or > 2000)
        {
            throw new ArgumentException("Description must be between 1 and 2000 characters.");
        }

        if (!AllowedSeverities.Contains(normalizedSeverity))
        {
            throw new ArgumentException("Severity must be low, medium, high, or critical.");
        }

        return (normalizedCode, normalizedName, normalizedDescription, normalizedSeverity, normalizedTargetActorType);
    }

    private static string NormalizeTargetActorType(string? targetActorType)
    {
        var normalized = (targetActorType ?? string.Empty).Trim().ToUpperInvariant();
        if (!AllowedTargetActorTypes.Contains(normalized))
        {
            throw new ArgumentException("TargetActorType must be CUSTOMER, SUPPORTER, or GENERAL.");
        }

        return normalized;
    }

    private static string NormalizeBehaviorCode(string submittedCode, string targetActorType)
    {
        var submittedActorType = AllowedTargetActorTypes.FirstOrDefault(actorType =>
            submittedCode.StartsWith($"{actorType}_", StringComparison.Ordinal));
        if (submittedActorType is not null &&
            !string.Equals(submittedActorType, targetActorType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"BehaviorCode prefix {submittedActorType}_ does not match TargetActorType {targetActorType}.");
        }

        var suffix = submittedActorType is null
            ? submittedCode
            : submittedCode[(submittedActorType.Length + 1)..];
        if (string.IsNullOrWhiteSpace(suffix))
        {
            throw new ArgumentException("BehaviorCode must include a code after the actor prefix.");
        }

        return $"{targetActorType}_{suffix}";
    }

    private static string? NormalizeOptionalSeverity(string? severity)
    {
        if (string.IsNullOrWhiteSpace(severity)) return null;
        var normalized = severity.Trim().ToLowerInvariant();
        if (!AllowedSeverities.Contains(normalized))
        {
            throw new ArgumentException("Severity must be low, medium, high, or critical.");
        }
        return normalized;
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

    private static void EnsureValidId(Guid behaviorId)
    {
        if (behaviorId == Guid.Empty)
        {
            throw new ArgumentException("BehaviorId cannot be empty.");
        }
    }

    private static ViolationBehaviorDto Map(ViolationBehavior behavior) => new(
        behavior.BehaviorId,
        behavior.BehaviorCode,
        behavior.BehaviorName,
        behavior.Description,
        behavior.Severity,
        behavior.IsActive,
        behavior.TargetActorType,
        behavior.CreatedAt,
        behavior.UpdatedAt);

    private Task PublishCatalogChangedAsync(
        ViolationBehavior behavior,
        string operation,
        CancellationToken cancellationToken)
    {
        if (_realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => _realtimePublisher.PublishViolationCatalogChangedAsync(
                new CatalogChangedDto(
                    Guid.NewGuid(), behavior.BehaviorId, behavior.BehaviorId,
                    operation, behavior.TargetActorType, DateTime.UtcNow),
                cancellationToken),
            _logger,
            CredibilityRealtimeConstants.ViolationCatalogChangedEvent,
            behavior.BehaviorId,
            cancellationToken);
    }
}
