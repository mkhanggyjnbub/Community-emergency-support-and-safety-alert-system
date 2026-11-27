using SOS.BLL.Policies.Credibility;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.SupporterPerformance;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class SupporterPerformanceService(
    ISupporterPerformanceRepository repository,
    TimeProvider timeProvider,
    ICredibilitySupportNotifier? notifier = null,
    ILogger<SupporterPerformanceService>? logger = null,
    ICredibilitySupportRealtimePublisher? realtimePublisher = null) : ISupporterPerformanceService
{
    public async Task<SupportPointResponseDto> GetSupportPointsAsync(
        Guid actorId,
        string actorRole,
        Guid? targetUserId,
        CancellationToken cancellationToken = default)
    {
        var target = ResolveTarget(actorId, actorRole, targetUserId, allowMapModerator: false);
        var user = await repository.GetUserAsync(target, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{target}' was not found.");
        if (!HasSupporterHistory(user))
            throw new InvalidOperationException("Support points are only available for Supporters or demoted former Supporters.");
        return new SupportPointResponseDto(
            user.AppUserId,
            user.FullName,
            user.SupporterPerformance?.CurrentSupportPoints ?? 0,
            user.UserType,
            user.SupporterStatus,
            user.ToLifecycleSummary(timeProvider.GetUtcNow().UtcDateTime));
    }

    public async Task<SupporterPerformanceResponseDto> GetPerformanceAsync(
        Guid actorId,
        string actorRole,
        Guid? targetUserId,
        CancellationToken cancellationToken = default)
    {
        var target = await ResolvePerformanceTargetAsync(
            actorId,
            actorRole,
            targetUserId,
            cancellationToken);
        var user = await repository.GetUserAsync(target, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{target}' was not found.");
        if (!HasSupporterHistory(user))
            throw new InvalidOperationException("Performance is only available for Supporters or demoted former Supporters.");
        var metrics = await repository.GetTaskMetricsAsync(target, cancellationToken);
        // Active assignments have no final outcome yet, so they must not lower the success rate.
        var completedDecisions = metrics.Completed + metrics.Cancelled + metrics.Declined;
        var successRate = completedDecisions == 0
            ? 0
            : Math.Round((decimal)metrics.Completed * 100 / completedDecisions, 2);
        var mayViewSupportPoints = target == actorId && HasSupporterHistory(user) ||
                                   IsRole(actorRole, "Supporter") ||
                                   IsRole(actorRole, "Dispatcher") ||
                                   IsRole(actorRole, "Administrator");
        return new SupporterPerformanceResponseDto(
            user.AppUserId,
            user.FullName,
            user.UserType,
            mayViewSupportPoints ? user.SupporterPerformance?.CurrentSupportPoints : null,
            metrics.Assigned,
            metrics.Completed,
            metrics.Cancelled,
            metrics.Declined,
            successRate,
            metrics.AverageResponseSeconds,
            user.SupporterStatus,
            user.ToLifecycleSummary(timeProvider.GetUtcNow().UtcDateTime));
    }

    private async Task<Guid> ResolvePerformanceTargetAsync(
        Guid actorId,
        string actorRole,
        Guid? requested,
        CancellationToken cancellationToken)
    {
        var target = requested is { } id && id != Guid.Empty ? id : actorId;
        if (target == actorId) return target;
        if (IsRole(actorRole, "Administrator") ||
            IsRole(actorRole, "Dispatcher") ||
            IsRole(actorRole, "MapModerator"))
            return target;
        if (IsRole(actorRole, "Customer") &&
            await repository.HasCustomerSupportRelationshipAsync(actorId, target, cancellationToken))
            return target;
        throw new UnauthorizedAccessException("You cannot view another user's supporter performance.");
    }

    public async Task<SupportPointHistoryListDto> GetHistoryAsync(
        Guid actorId,
        string actorRole,
        Guid? targetUserId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var target = ResolveTarget(actorId, actorRole, targetUserId, allowMapModerator: false);
        var user = await repository.GetUserAsync(target, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{target}' was not found.");
        if (!HasSupporterHistory(user))
            throw new InvalidOperationException("Support point history is only available for Supporters or demoted former Supporters.");
        pageNumber = Math.Max(1, pageNumber);
        pageSize = pageSize is >= 1 and <= 100 ? pageSize : 10;
        var (items, total) = await repository.GetHistoryAsync(target, pageNumber, pageSize, cancellationToken);
        return new SupportPointHistoryListDto(
            target,
            items.Select(MapHistory).ToArray(),
            pageNumber,
            pageSize,
            total,
            (int)Math.Ceiling((double)total / pageSize));
    }

    public async Task<SupportPointHistoryItemDto> UpdatePointsAsync(
        Guid administratorId,
        string actorRole,
        UpdateSupportPointsRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!IsRole(actorRole, "Administrator"))
            throw new UnauthorizedAccessException("Only Administrators can update support points.");
        if (request.TargetUserId == Guid.Empty || request.PointDelta == 0)
            throw new ArgumentException("A target Supporter and a non-zero point change are required.");
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 5 or > 500)
            throw new ArgumentException("Reason must contain between 5 and 500 characters.");
        var key = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? Guid.NewGuid().ToString("N")
            : request.IdempotencyKey.Trim();
        var history = await repository.UpdatePointsAsync(
            request.TargetUserId,
            administratorId,
            request.PointDelta,
            reason,
            key,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
        await TryNotifyAsync(
            () => notifier!.NotifySupportPointChangedAsync(
                administratorId,
                request.TargetUserId,
                history.SupportPointHistoryId,
                history.PointDelta,
                history.BalanceAfter,
                history.Reason,
                cancellationToken),
            NotificationConstants.SupportPointChangedType,
            history.SupportPointHistoryId,
            cancellationToken);
        var updatedUser = await repository.GetUserAsync(request.TargetUserId, cancellationToken);
        var lifecycleEvent = updatedUser?.SupporterPerformance is null
            ? null
            : SupporterLifecycleJson.ReadEvents(updatedUser.SupporterPerformance.LifecycleData)
                .FirstOrDefault(item => item.SupportPointHistoryId == history.SupportPointHistoryId);
        if (updatedUser is not null && lifecycleEvent is not null)
        {
            var lifecycle = updatedUser.ToLifecycleSummary(timeProvider.GetUtcNow().UtcDateTime);
            await TryNotifyAsync(
                () => notifier!.NotifySupporterLifecycleChangedAsync(
                    updatedUser.AppUserId,
                    lifecycleEvent.EventType,
                    updatedUser.SupporterStatus,
                    history.BalanceAfter,
                    lifecycleEvent.Reason,
                    lifecycle?.CooldownUntil,
                    cancellationToken),
                "supporter_lifecycle_changed",
                lifecycleEvent.EventId,
                cancellationToken);
            await PublishSupporterLifecycleChangedAsync(
                updatedUser.AppUserId,
                lifecycleEvent.EventType,
                lifecycleEvent.EventId,
                cancellationToken);
        }
        await PublishSupportPointsChangedAsync(
            request.TargetUserId,
            "manual_adjustment",
            history.SupportPointHistoryId,
            cancellationToken);
        return MapHistory(history);
    }

    public async Task<SupportPointRestoreRequestResponseDto> CreateRestoreRequestAsync(
        Guid supporterId,
        string actorRole,
        CreateSupportPointRestoreRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!IsRole(actorRole, "Supporter") && !IsRole(actorRole, "Customer"))
            throw new UnauthorizedAccessException("Only Supporters or demoted former Supporters can request restoration of support points.");
        if (IsRole(actorRole, "Customer"))
        {
            var requester = await repository.GetUserAsync(supporterId, cancellationToken)
                ?? throw new KeyNotFoundException("Account not found.");
            if (!string.Equals(requester.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase) ||
                requester.SupporterPerformance is null)
                throw new UnauthorizedAccessException(
                    "Only demoted former Supporters can request Support Point restoration as a Customer.");
        }
        var content = request.RequestContent?.Trim() ?? string.Empty;
        if (content.Length is < 10 or > 2000)
            throw new ArgumentException("Request content must contain between 10 and 2000 characters.");
        var history = await repository.GetHistoryByIdAsync(request.SupportPointHistoryId, cancellationToken)
            ?? throw new KeyNotFoundException("The support point history entry was not found.");
        if (history.SupporterUserId != supporterId)
            throw new UnauthorizedAccessException("You can only request restoration for your own support point history.");
        if (history.ViolationRecord?.AppealDeadline is not null)
            throw new InvalidOperationException("Use Penalty Appeals to dispute this decision.");

        if (history.PointDelta >= 0)
            throw new InvalidOperationException("Only a support point deduction can be restored.");
        if (history.PointRestoreRequests.Any(item =>
                string.Equals(item.Status, "approved", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("This support point deduction has already been restored.");
        if (await repository.HasPendingRestoreRequestAsync(supporterId, history.SupportPointHistoryId, cancellationToken))
            throw new InvalidOperationException("A restore request for this deduction is already pending.");
        var created = await repository.AddRestoreRequestAsync(new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = supporterId,
            SupportPointHistoryId = history.SupportPointHistoryId,
            RequestContent = content,
            Status = "pending",
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        }, cancellationToken);
        await TryNotifyAsync(
            () => notifier!.NotifySupportRestoreRequestedAsync(
                supporterId,
                created.RestoreRequestId,
                cancellationToken,
                RestoreRequestReviewPolicy.ResolveSourceRole(history.ViolationRecord?.SourceReport)),
            NotificationConstants.SupportRestoreRequestedType,
            created.RestoreRequestId,
            cancellationToken);
        await PublishRestoreRequestChangedAsync(
            created.RequesterUserId,
            created.RestoreRequestId,
            "created",
            created.Status,
            cancellationToken,
            RestoreRequestReviewPolicy.ResolveSourceRole(history.ViolationRecord?.SourceReport));
        return new SupportPointRestoreRequestResponseDto(
            created.RestoreRequestId,
            created.RequesterUserId,
            created.SupportPointHistoryId!.Value,
            created.RequestContent,
            created.Status,
            created.CreatedAt);
    }

    public async Task<SupportPointRestoreRequestListResponseDto> GetRestoreRequestsAsync(
        string actorRole,
        SupportPointRestoreRequestListRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(actorRole);
        var normalizedStatus = NormalizeRestoreStatus(request.Status);
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = request.PageSize is >= 1 and <= 100 ? request.PageSize : 10;
        var (items, totalCount) = await repository.GetPagedRestoreRequestsAsync(
            request.RequesterUserId,
            normalizedStatus,
            pageNumber,
            pageSize,
            staffRole,
            cancellationToken);

        return new SupportPointRestoreRequestListResponseDto(
            totalCount,
            pageNumber,
            pageSize,
            (int)Math.Ceiling((double)totalCount / pageSize),
            items.Select(MapRestoreRequest).ToArray());
    }

    public async Task<SupportPointRestoreRequestDetailDto> GetRestoreRequestByIdAsync(
        string actorRole,
        Guid restoreRequestId,
        CancellationToken cancellationToken = default)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(actorRole);
        if (restoreRequestId == Guid.Empty)
            throw new ArgumentException("Restore request ID is required.", nameof(restoreRequestId));

        var request = await repository.GetRestoreRequestByIdAsync(restoreRequestId, staffRole, cancellationToken)
            ?? throw new KeyNotFoundException(
                $"Support Point restore request with ID '{restoreRequestId}' was not found.");
        return MapRestoreRequest(request);
    }

    public async Task<SupportPointRestoreRequestDetailDto> ReviewRestoreRequestAsync(
        Guid reviewerStaffId,
        string actorRole,
        Guid restoreRequestId,
        ReviewSupportPointRestoreRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(actorRole);
        if (reviewerStaffId == Guid.Empty || restoreRequestId == Guid.Empty)
            throw new ArgumentException("Reviewer and restore request IDs are required.", nameof(request));

        var decision = request.Decision?.Trim().ToLowerInvariant();
        if (decision is not ("approved" or "rejected"))
            throw new ArgumentException("Decision must be approved or rejected.", nameof(request));

        var reviewNote = request.ReviewNote?.Trim() ?? string.Empty;
        if (reviewNote.Length is < 5 or > 1000)
            throw new ArgumentException("ReviewNote must be between 5 and 1000 characters.", nameof(request));

        var existing = await repository.GetRestoreRequestByIdAsync(restoreRequestId, staffRole, cancellationToken)
            ?? throw new KeyNotFoundException(
                $"Support Point restore request with ID '{restoreRequestId}' was not found.");
        if (!string.Equals(existing.Status, "pending", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This restore request has already been reviewed.");
        var previousUserType = existing.RequesterUser.UserType;
        var previousSupporterStatus = existing.RequesterUser.SupporterStatus;

        var history = existing.SupportPointHistory
            ?? throw new InvalidOperationException(
                "The restore request is missing its Support Point history entry.");
        if (history.PointDelta >= 0)
            throw new InvalidOperationException("Only a Support Point deduction can be restored.");

        int? restoredPoints = null;
        if (decision == "approved")
        {
            var maximumRestorable = history.PointDelta == int.MinValue
                ? int.MaxValue
                : Math.Abs(history.PointDelta);
            restoredPoints = request.RestoredPoints;
            if (restoredPoints is null or < 1 || restoredPoints > maximumRestorable)
            {
                throw new ArgumentException(
                    $"RestoredPoints must be between 1 and {maximumRestorable}.",
                    nameof(request));
            }
        }
        else if (request.RestoredPoints.HasValue)
        {
            throw new ArgumentException(
                "RestoredPoints must be omitted when rejecting a restore request.",
                nameof(request));
        }

        var reviewed = await repository.ReviewRestoreRequestAsync(
            restoreRequestId,
            reviewerStaffId,
            staffRole,
            decision,
            restoredPoints,
            reviewNote,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
        await TryNotifyAsync(
            () => notifier!.NotifySupportRestoreReviewedAsync(
                reviewerStaffId,
                reviewed.RequesterUserId,
                reviewed.RestoreRequestId,
                decision,
                reviewed.RestoredPoints,
                reviewNote,
                cancellationToken),
            NotificationConstants.SupportRestoreReviewedType,
            reviewed.RestoreRequestId,
            cancellationToken);
        await PublishRestoreRequestChangedAsync(
            reviewed.RequesterUserId,
            reviewed.RestoreRequestId,
            "reviewed",
            reviewed.Status,
            cancellationToken,
            staffRole);
        if (string.Equals(reviewed.Status, "approved", StringComparison.OrdinalIgnoreCase))
        {
            await PublishSupportPointsChangedAsync(
                reviewed.RequesterUserId,
                "restoration",
                reviewed.RestoreRequestId,
                cancellationToken);
            var updatedUser = await repository.GetUserAsync(
                reviewed.RequesterUserId, cancellationToken);
            if (updatedUser?.SupporterPerformance is not null &&
                (!string.Equals(previousUserType, updatedUser.UserType, StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(previousSupporterStatus, updatedUser.SupporterStatus,
                     StringComparison.OrdinalIgnoreCase)))
            {
                var lifecycle = updatedUser.ToLifecycleSummary(
                    timeProvider.GetUtcNow().UtcDateTime);
                await TryNotifyAsync(
                    () => notifier!.NotifySupporterLifecycleChangedAsync(
                        updatedUser.AppUserId,
                        "support_point_restoration_status_changed",
                        updatedUser.SupporterStatus,
                        updatedUser.SupporterPerformance.CurrentSupportPoints,
                        "An approved Support Point restoration changed your Supporter status.",
                        lifecycle?.CooldownUntil,
                        cancellationToken),
                    "supporter_lifecycle_changed",
                    updatedUser.AppUserId,
                    cancellationToken);
                await PublishSupporterLifecycleChangedAsync(
                    updatedUser.AppUserId,
                    "support_point_restoration_status_changed",
                    reviewed.RestoreRequestId,
                    cancellationToken);
            }
        }
        return MapRestoreRequest(reviewed);
    }

    private static Guid ResolveTarget(Guid actorId, string role, Guid? requested, bool allowMapModerator)
    {
        var target = requested is { } id && id != Guid.Empty ? id : actorId;
        if (target == actorId) return target;
        var elevated = IsRole(role, "Administrator") || IsRole(role, "Dispatcher") ||
                       (allowMapModerator && IsRole(role, "MapModerator"));
        if (!elevated) throw new UnauthorizedAccessException("You cannot view another user's supporter performance.");
        return target;
    }

    private static bool IsRole(string actual, string expected) =>
        string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

    private static bool HasSupporterHistory(AppUser user) =>
        string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(user.UserType, "Customer", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(user.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase) &&
        user.SupporterPerformance is not null;

    private static void EnsureAdministrator(string actorRole, string action)
    {
        if (!IsRole(actorRole, "Administrator") && !IsRole(actorRole, "Admin"))
            throw new UnauthorizedAccessException($"Only Administrators can {action}.");
    }

    private static string? NormalizeRestoreStatus(string? status)
    {
        var normalized = status?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(normalized) &&
            normalized is not ("pending" or "approved" or "rejected"))
            throw new ArgumentException("Status must be pending, approved, or rejected.", nameof(status));
        return string.IsNullOrEmpty(normalized) ? null : normalized;
    }

    private static SupportPointRestoreRequestDetailDto MapRestoreRequest(PointRestoreRequest request)
    {
        var history = request.SupportPointHistory
            ?? throw new InvalidOperationException(
                "The restore request is missing its Support Point history entry.");
        var deductedPoints = history.PointDelta == int.MinValue
            ? int.MaxValue
            : Math.Abs(history.PointDelta);
        return new SupportPointRestoreRequestDetailDto(
            request.RestoreRequestId,
            request.RequesterUserId,
            request.RequesterUser.FullName,
            request.RequesterUser.Email,
            history.SupportPointHistoryId,
            deductedPoints,
            history.BalanceAfter,
            history.Reason,
            history.CreatedAt,
            request.RequestContent,
            request.Status,
            request.RestoredPoints,
            request.ReviewNote,
            request.ReviewedByStaffId,
            request.CreatedAt,
            request.ReviewedAt, history.ViolationRecord?.SourceReportId);
    }

    private static SupportPointHistoryItemDto MapHistory(SupportPointHistory history) => new(
        history.SupportPointHistoryId,
        history.PointDelta,
        history.BalanceAfter,
        history.EventType,
        history.Reason,
        history.CreatedAt,
        history.PointRestoreRequests.OrderByDescending(item => item.CreatedAt).FirstOrDefault()?.Status,
        history.RescueRequestId,
        history.ViolationRecordId,
        history.SourceRestoreRequestId,
        history.PerformedByStaffId,
        history.PointDelta < 0 && history.ViolationRecord?.AppealDeadline is not null ? history.ViolationRecordId : null);

    private async Task TryNotifyAsync(
        Func<Task> notification,
        string notificationType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        if (notifier is null) return;
        try
        {
            await notification();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger?.LogError(
                exception,
                "Notification {NotificationType} for target {TargetId} could not be queued.",
                notificationType,
                targetId);
        }
    }

    private Task PublishSupportPointsChangedAsync(
        Guid userId,
        string changeType,
        Guid? resourceId,
        CancellationToken cancellationToken)
    {
        if (realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => realtimePublisher.PublishSupportPointsChangedAsync(
                new AccountMetricChangedDto(
                    Guid.NewGuid(), userId, changeType, resourceId,
                    timeProvider.GetUtcNow().UtcDateTime),
                cancellationToken),
            logger,
            CredibilityRealtimeConstants.SupportPointsChangedEvent,
            resourceId ?? userId,
            cancellationToken);
    }

    private Task PublishSupporterLifecycleChangedAsync(
        Guid userId,
        string changeType,
        Guid? resourceId,
        CancellationToken cancellationToken)
    {
        if (realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => realtimePublisher.PublishSupporterLifecycleChangedAsync(
                new AccountMetricChangedDto(
                    Guid.NewGuid(), userId, changeType, resourceId,
                    timeProvider.GetUtcNow().UtcDateTime),
                cancellationToken),
            logger,
            CredibilityRealtimeConstants.SupporterLifecycleChangedEvent,
            resourceId ?? userId,
            cancellationToken);
    }

    private Task PublishRestoreRequestChangedAsync(
        Guid requesterUserId,
        Guid restoreRequestId,
        string operation,
        string status,
        CancellationToken cancellationToken,
        string staffRole)
    {
        if (realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => realtimePublisher.PublishRestoreRequestChangedAsync(
                new RestoreRequestChangedDto(
                    Guid.NewGuid(), requesterUserId, restoreRequestId,
                    "support_points", operation, status,
                    timeProvider.GetUtcNow().UtcDateTime, staffRole),
                cancellationToken),
            logger,
            CredibilityRealtimeConstants.RestoreRequestChangedEvent,
            restoreRequestId,
            cancellationToken);
    }
}
