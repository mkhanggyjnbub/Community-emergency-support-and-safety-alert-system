using SOS.BLL.DTOs.Penalties;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class PenaltyService : IPenaltyService
{
    private readonly IPenaltyRepository _repository;

    public PenaltyService(IPenaltyRepository repository)
    {
        _repository = repository;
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
            request.SuspensionMinutes,
            cancellationToken);
        var now = DateTime.UtcNow;
        var penalty = new Penalty
        {
            PenaltyId = Guid.NewGuid(),
            BehaviorId = values.BehaviorId,
            PenaltyName = values.Name,
            CredibilityDeduction = values.CredibilityDeduction,
            SuspensionMinutes = values.SuspensionMinutes,
            IsActive = request.IsActive,
            CreatedByStaffId = createdByStaffId,
            UpdatedAt = now
        };

        await _repository.AddAsync(penalty, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(penalty.PenaltyId, includeInactive: true, cancellationToken);
    }

    public async Task<PenaltyDto> UpdateAsync(
        Guid penaltyId,
        UpdatePenaltyDto request,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(penaltyId, nameof(penaltyId));
        var values = await ValidateAsync(
            request.BehaviorId,
            request.PenaltyName,
            request.CredibilityDeduction,
            request.SuspensionMinutes,
            cancellationToken);
        var penalty = await _repository.GetByIdAsync(
            penaltyId,
            asTracking: true,
            cancellationToken);
        if (penalty is null)
        {
            throw new KeyNotFoundException($"Penalty with ID '{penaltyId}' was not found.");
        }

        penalty.BehaviorId = values.BehaviorId;
        penalty.PenaltyName = values.Name;
        penalty.CredibilityDeduction = values.CredibilityDeduction;
        penalty.SuspensionMinutes = values.SuspensionMinutes;
        penalty.IsActive = request.IsActive;
        penalty.UpdatedAt = DateTime.UtcNow;

        await _repository.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(penaltyId, includeInactive: true, cancellationToken);
    }

    public async Task DeleteAsync(
        Guid penaltyId,
        CancellationToken cancellationToken = default)
    {
        EnsureValidId(penaltyId, nameof(penaltyId));
        var penalty = await _repository.GetByIdAsync(
            penaltyId,
            asTracking: true,
            cancellationToken);
        if (penalty is null)
        {
            throw new KeyNotFoundException($"Penalty with ID '{penaltyId}' was not found.");
        }

        if (await _repository.HasViolationRecordsAsync(penaltyId, cancellationToken))
        {
            throw new InvalidOperationException(
                "This penalty is already used by a violation record. Deactivate it instead of deleting it.");
        }

        _repository.Delete(penalty);
        await _repository.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Guid BehaviorId, string Name, int CredibilityDeduction, int SuspensionMinutes)> ValidateAsync(
        Guid behaviorId,
        string? name,
        int credibilityDeduction,
        int suspensionMinutes,
        CancellationToken cancellationToken)
    {
        EnsureValidId(behaviorId, nameof(behaviorId));
        var normalizedName = (name ?? string.Empty).Trim();
        if (normalizedName.Length is < 2 or > 150)
        {
            throw new ArgumentException("PenaltyName must be between 2 and 150 characters.");
        }

        if (credibilityDeduction < 0)
        {
            throw new ArgumentException("CredibilityDeduction cannot be negative.");
        }

        if (suspensionMinutes < 0)
        {
            throw new ArgumentException("SuspensionMinutes cannot be negative.");
        }

        if (!await _repository.BehaviorExistsAsync(behaviorId, cancellationToken))
        {
            throw new ArgumentException("BehaviorId must reference an existing violation behavior.");
        }

        return (behaviorId, normalizedName, credibilityDeduction, suspensionMinutes);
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
        if (normalized is not ("customer" or "supporter"))
        {
            throw new ArgumentException("Audience must be customer or supporter.");
        }
        return normalized;
    }

    private static PenaltyDto Map(Penalty penalty) => new(
        penalty.PenaltyId,
        penalty.BehaviorId,
        penalty.Behavior.BehaviorCode,
        penalty.Behavior.BehaviorName,
        penalty.PenaltyName,
        penalty.CredibilityDeduction,
        penalty.SuspensionMinutes,
        penalty.IsActive,
        penalty.CreatedByStaffId,
        penalty.UpdatedAt);
}
