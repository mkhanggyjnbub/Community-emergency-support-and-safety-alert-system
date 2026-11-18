using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.DTOs.Violations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class ViolationEnforcementService : IViolationEnforcementService
{
    private readonly IViolationEnforcementRepository _repository;
    private readonly ICredibilitySupportNotifier? _notifier;
    private readonly ILogger<ViolationEnforcementService>? _logger;
    private readonly ICredibilitySupportRealtimePublisher? _realtimePublisher;
    private readonly ICredibilityLevelChangeService? _levelChangeService;

    public ViolationEnforcementService(
        IViolationEnforcementRepository repository,
        ICredibilitySupportNotifier? notifier = null,
        ILogger<ViolationEnforcementService>? logger = null,
        ICredibilitySupportRealtimePublisher? realtimePublisher = null,
        ICredibilityLevelChangeService? levelChangeService = null)
    {
        _repository = repository;
        _notifier = notifier;
        _logger = logger;
        _realtimePublisher = realtimePublisher;
        _levelChangeService = levelChangeService;
    }

    public async Task<ViolationRecordResponseDto> ApplyAsync(
        Guid handledByStaffId,
        string actorRole,
        ApplyViolationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var authorized = string.Equals(actorRole, "Administrator", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(actorRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(actorRole, "Dispatcher", StringComparison.OrdinalIgnoreCase);
        if (!authorized || handledByStaffId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("Only an Administrator or Dispatcher can apply a violation penalty.");
        }
        if (request.UserId == Guid.Empty || request.PenaltyId == Guid.Empty)
        {
            throw new ArgumentException("UserId and PenaltyId are required.", nameof(request));
        }

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 5 or > 2000)
        {
            throw new ArgumentException("Reason must be between 5 and 2000 characters.", nameof(request));
        }

        var penalty = await _repository.GetActivePenaltyAsync(request.PenaltyId, cancellationToken)
            ?? throw new KeyNotFoundException($"Active penalty with ID '{request.PenaltyId}' was not found.");
        var requestKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? Guid.NewGuid().ToString("N")
            : request.IdempotencyKey.Trim();
        if (requestKey.Length > 200)
        {
            throw new ArgumentException("IdempotencyKey cannot exceed 200 characters.", nameof(request));
        }

        var (record, user) = await _repository.ApplyAsync(
            handledByStaffId,
            request.UserId,
            penalty.PenaltyId,
            penalty.BehaviorId,
            request.SourceReportId,
            reason,
            $"violation:{requestKey}",
            cancellationToken);

        await TryNotifyAsync(
            handledByStaffId,
            record,
            user,
            cancellationToken);
        await NotifyLevelChangeAsync(record, user.CredibilityScore, cancellationToken);
        await PublishAppliedChangesAsync(record, cancellationToken);

        return ToResponse(record, user);
    }

    public async Task<ViolationRecordResponseDto?> ApplyAutomaticAsync(
        Guid userId,
        string behaviorCode,
        string reason,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId is required.", nameof(userId));
        }

        var normalizedCode = behaviorCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizedCode.Length is < 2 or > 100)
        {
            throw new ArgumentException("BehaviorCode is invalid.", nameof(behaviorCode));
        }

        var normalizedReason = reason?.Trim() ?? string.Empty;
        if (normalizedReason.Length is < 5 or > 2000)
        {
            throw new ArgumentException("Reason must be between 5 and 2000 characters.", nameof(reason));
        }

        var normalizedKey = idempotencyKey?.Trim() ?? string.Empty;
        if (normalizedKey.Length is < 5 or > 200)
        {
            throw new ArgumentException("IdempotencyKey must be between 5 and 200 characters.", nameof(idempotencyKey));
        }

        var penalty = await _repository.GetActivePenaltyByBehaviorCodeAsync(
                normalizedCode,
                cancellationToken)
            ?? throw new KeyNotFoundException(
                $"No active penalty is configured for behavior '{normalizedCode}'.");

        try
        {
            var (record, user) = await _repository.ApplyAsync(
                null,
                userId,
                penalty.PenaltyId,
                penalty.BehaviorId,
                null,
                normalizedReason,
                $"automatic:{normalizedKey}",
                cancellationToken);
            await TryNotifyAsync(null, record, user, cancellationToken);
            await NotifyLevelChangeAsync(record, user.CredibilityScore, cancellationToken);
            await PublishAppliedChangesAsync(record, cancellationToken);
            return ToResponse(record, user);
        }
        catch (InvalidOperationException exception)
            when (exception.Message == "This violation has already been applied.")
        {
            return null;
        }
    }

    private async Task TryNotifyAsync(
        Guid? handledByStaffId,
        SOS.DAL.Entities.ViolationRecord record,
        SOS.DAL.Entities.AppUser user,
        CancellationToken cancellationToken)
    {
        if (_notifier is null) return;
        try
        {
            await _notifier.NotifyViolationAppliedAsync(
                handledByStaffId,
                record.UserId,
                record.ViolationRecordId,
                record.AppliedCredibilityDeduction,
                record.AppliedSupportPointDeduction,
                user.CredibilityScore,
                record.AppliedSuspensionMinutes,
                record.AppliedPermanentSuspension,
                record.Reason,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger?.LogError(
                exception,
                "Notification {NotificationType} for violation {ViolationRecordId} could not be queued.",
                NotificationConstants.ViolationPenaltyAppliedType,
                record.ViolationRecordId);
        }
    }

    private static ViolationRecordResponseDto ToResponse(
        SOS.DAL.Entities.ViolationRecord record,
        SOS.DAL.Entities.AppUser user) => new(
            record.ViolationRecordId,
            record.UserId,
            record.BehaviorId,
            record.PenaltyId,
            record.AppliedCredibilityDeduction,
            record.AppliedSupportPointDeduction,
            user.CredibilityScore,
            record.AppliedSuspensionMinutes,
            record.AppliedPermanentSuspension,
            user.SuspendedUntil,
            record.Status,
            record.Reason,
            record.CreatedAt);

    private async Task PublishAppliedChangesAsync(
        SOS.DAL.Entities.ViolationRecord record,
        CancellationToken cancellationToken)
    {
        if (_realtimePublisher is null) return;
        if (record.AppliedCredibilityDeduction > 0)
        {
            await RealtimePublishHelper.TryPublishAsync(
                () => _realtimePublisher.PublishCredibilityChangedAsync(
                    new AccountMetricChangedDto(
                        Guid.NewGuid(), record.UserId, "violation_penalty",
                        record.ViolationRecordId, DateTime.UtcNow),
                    cancellationToken),
                _logger,
                CredibilityRealtimeConstants.CredibilityChangedEvent,
                record.ViolationRecordId,
                cancellationToken);
        }

        if (record.AppliedSupportPointDeduction > 0)
        {
            await RealtimePublishHelper.TryPublishAsync(
                () => _realtimePublisher.PublishSupportPointsChangedAsync(
                    new AccountMetricChangedDto(
                        Guid.NewGuid(), record.UserId, "violation_penalty",
                        record.ViolationRecordId, DateTime.UtcNow),
                    cancellationToken),
                _logger,
                CredibilityRealtimeConstants.SupportPointsChangedEvent,
                record.ViolationRecordId,
                cancellationToken);
        }
    }

    private Task NotifyLevelChangeAsync(
        SOS.DAL.Entities.ViolationRecord record,
        int newScore,
        CancellationToken cancellationToken)
    {
        if (_levelChangeService is null || record.AppliedCredibilityDeduction <= 0)
            return Task.CompletedTask;

        return _levelChangeService.NotifyIfLevelChangedAsync(
            record.UserId,
            newScore + record.AppliedCredibilityDeduction,
            newScore,
            cancellationToken);
    }
}
