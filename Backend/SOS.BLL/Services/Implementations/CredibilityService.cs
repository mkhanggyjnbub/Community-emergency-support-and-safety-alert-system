using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Mappings;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class CredibilityService : ICredibilityService
{
    private const int CheckInRewardIntervalDays = 7;
    private const int CheckInBaseRewardPoints = 7;
    private const int CheckInMaximumStreakBonusPoints = 3;
    private static readonly TimeZoneInfo VietnamTimeZone = TimeZoneInfo.CreateCustomTimeZone(
        "Asia/Ho_Chi_Minh",
        TimeSpan.FromHours(7),
        "Vietnam Standard Time",
        "Vietnam Standard Time");
    private readonly ICredibilityRepository _credibilityRepository;
    private readonly ICredibilitySupportNotifier? _notifier;
    private readonly ILogger<CredibilityService>? _logger;
    private readonly ICredibilitySupportRealtimePublisher? _realtimePublisher;
    private readonly ICredibilityLevelChangeService? _levelChangeService;
    private readonly PenaltyAppealService? _penaltyAppeals;

    public CredibilityService(
        ICredibilityRepository credibilityRepository,
        ICredibilitySupportNotifier? notifier = null,
        ILogger<CredibilityService>? logger = null,
        ICredibilitySupportRealtimePublisher? realtimePublisher = null,
        ICredibilityLevelChangeService? levelChangeService = null,
        PenaltyAppealService? penaltyAppeals = null)
    {
        _credibilityRepository = credibilityRepository;
        _notifier = notifier;
        _logger = logger;
        _realtimePublisher = realtimePublisher;
        _levelChangeService = levelChangeService;
        _penaltyAppeals = penaltyAppeals;
    }

    public async Task<CredibilityResponseDto> GetCurrentCredibilityAsync(
        Guid currentUserId,
        string currentUserRole,
        CredibilityRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var canViewOtherUsers = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentUserRole, "Administrator", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentUserRole, "Dispatcher", StringComparison.OrdinalIgnoreCase);

        var targetUserId = currentUserId;

        if (request.TargetUserId.HasValue && request.TargetUserId.Value != Guid.Empty && request.TargetUserId.Value != currentUserId)
        {
            if (!canViewOtherUsers)
            {
                throw new UnauthorizedAccessException("This role cannot view another user's credibility score.");
            }
            targetUserId = request.TargetUserId.Value;
        }

        var user = await _credibilityRepository.GetUserCredibilityWithHistoryAsync(targetUserId, 10, cancellationToken);
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{targetUserId}' was not found.");
        }

        var credibilityStatus = CredibilityLevels.GetLevel(user.CredibilityScore).ToString();

        var histories = user.CredibilityHistories
            .Select(h => MapCredibilityHistory(h, targetUserId))
            .ToList();

        return new CredibilityResponseDto(
            UserId: user.AppUserId,
            FullName: user.FullName,
            Email: user.Email,
            UserType: user.UserType,
            CredibilityScore: user.CredibilityScore,
            CredibilityStatus: credibilityStatus,
            RecentHistories: histories,
            SupportPoints: user.SupporterPerformance?.CurrentSupportPoints,
            TasksDone: user.SupporterPerformance is null ? null : user.SupporterPerformance.CompletedRescues + user.SupporterPerformance.CancelledRescues,
            TasksResolved: user.SupporterPerformance?.CompletedRescues,
            AvgResponseSeconds: user.SupporterPerformance?.AverageResponseSeconds,
            SupporterStatus: user.SupporterStatus,
            SupporterLifecycle: user.ToLifecycleSummary(DateTime.UtcNow)
        );
    }

    public async Task<CredibilityHistoryListResponseDto> GetCredibilityHistoryAsync(
        Guid currentUserId,
        string currentUserRole,
        CredibilityHistoryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isElevatedRole = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Administrator", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Dispatcher", StringComparison.OrdinalIgnoreCase);

        var targetUserId = currentUserId;

        if (request.TargetUserId.HasValue && request.TargetUserId.Value != Guid.Empty && request.TargetUserId.Value != currentUserId)
        {
            if (!isElevatedRole)
            {
                throw new UnauthorizedAccessException("Only Administrators or Dispatchers can view credibility history of other users.");
            }
            targetUserId = request.TargetUserId.Value;
        }

        var user = await _credibilityRepository.GetUserByIdAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            throw new KeyNotFoundException($"User with ID '{targetUserId}' was not found.");
        }

        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize is < 1 or > 100 ? 10 : request.PageSize;

        var (items, totalCount) = await _credibilityRepository.GetPagedCredibilityHistoryAsync(
            targetUserId,
            pageNumber,
            pageSize,
            request.FromDate,
            request.ToDate,
            request.SearchReason,
            cancellationToken);

        var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        var mappedItems = items
            .Select(h => MapCredibilityHistory(h, targetUserId))
            .ToList();

        return new CredibilityHistoryListResponseDto(
            UserId: user.AppUserId,
            FullName: user.FullName,
            Email: user.Email,
            TotalItems: totalCount,
            PageNumber: pageNumber,
            PageSize: pageSize,
            TotalPages: totalPages,
            Items: mappedItems
        );
    }

    public async Task<CredibilityResponseDto> UpdateCredibilityPointAsync(
        Guid currentUserId,
        string currentUserRole,
        UpdateCredibilityRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isAdministrator = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(currentUserRole, "Administrator", StringComparison.OrdinalIgnoreCase);

        if (!isAdministrator)
        {
            throw new UnauthorizedAccessException("Only Administrators can update user credibility points.");
        }

        if (request.TargetUserId == Guid.Empty)
        {
            throw new ArgumentException("TargetUserId cannot be empty.", nameof(request));
        }

        if (request.PointDelta == 0)
        {
            throw new ArgumentException("PointDelta must be non-zero.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ArgumentException("Reason for updating credibility point is required.", nameof(request));
        }

        var updatedUser = await _credibilityRepository.UpdateUserCredibilityPointAsync(
            request.TargetUserId,
            request.PointDelta,
            request.Reason.Trim(),
            request.RuleId,
            request.IdempotencyKey,
            cancellationToken: cancellationToken);

        if (updatedUser is null)
        {
            throw new KeyNotFoundException($"User with ID '{request.TargetUserId}' was not found.");
        }

        var credibilityStatus = CredibilityLevels.GetLevel(updatedUser.CredibilityScore).ToString();

        var appliedHistory = updatedUser.CredibilityHistories
            .OrderByDescending(history => history.CreatedAt)
            .FirstOrDefault();
        if (appliedHistory is not null)
        {
            await TryNotifyAsync(
                () => _notifier!.NotifyCredibilityPointChangedAsync(
                    currentUserId,
                    updatedUser.AppUserId,
                    appliedHistory.HistoryId,
                    appliedHistory.PointDelta,
                    appliedHistory.BalanceAfter,
                    appliedHistory.Reason,
                    cancellationToken),
                NotificationConstants.CredibilityPointChangedType,
                updatedUser.AppUserId,
                cancellationToken);
            await NotifyLevelChangeAsync(
                updatedUser.AppUserId,
                appliedHistory.BalanceAfter - appliedHistory.PointDelta,
                appliedHistory.BalanceAfter,
                cancellationToken);
        }
        await PublishCredibilityChangedAsync(
            updatedUser.AppUserId,
            "manual_adjustment",
            appliedHistory?.HistoryId,
            cancellationToken);

        var histories = updatedUser.CredibilityHistories
            .Select(h => MapCredibilityHistory(h, request.TargetUserId))
            .ToList();

        return new CredibilityResponseDto(
            UserId: updatedUser.AppUserId,
            FullName: updatedUser.FullName,
            Email: updatedUser.Email,
            UserType: updatedUser.UserType,
            CredibilityScore: updatedUser.CredibilityScore,
            CredibilityStatus: credibilityStatus,
            RecentHistories: histories,
            SupportPoints: updatedUser.SupporterPerformance?.CurrentSupportPoints,
            TasksDone: updatedUser.SupporterPerformance is null ? null : updatedUser.SupporterPerformance.CompletedRescues + updatedUser.SupporterPerformance.CancelledRescues,
            TasksResolved: updatedUser.SupporterPerformance?.CompletedRescues,
            AvgResponseSeconds: updatedUser.SupporterPerformance?.AverageResponseSeconds,
            SupporterStatus: updatedUser.SupporterStatus,
            SupporterLifecycle: updatedUser.ToLifecycleSummary(DateTime.UtcNow)
        );
    }

    public async Task<CredibilityRestoreRequestResponseDto> CreateRestoreRequestAsync(
        Guid currentUserId,
        string currentUserRole,
        CreateCredibilityRestoreRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var isEligibleRole = string.Equals(currentUserRole, "Customer", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(currentUserRole, "Supporter", StringComparison.OrdinalIgnoreCase);

        if (!isEligibleRole)
        {
            throw new UnauthorizedAccessException("Only customers or supporters can request credibility restoration.");
        }

        if (currentUserId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("The authenticated user is invalid.");
        }

        if (request.CredibilityHistoryId == Guid.Empty)
        {
            throw new ArgumentException("CredibilityHistoryId cannot be empty.", nameof(request));
        }

        var content = request.RequestContent?.Trim() ?? string.Empty;
        if (content.Length is < 10 or > 2000)
        {
            throw new ArgumentException("RequestContent must be between 10 and 2000 characters.", nameof(request));
        }

        var history = await _credibilityRepository.GetCredibilityHistoryByIdAsync(
            request.CredibilityHistoryId,
            cancellationToken);

        if (history is null)
        {
            throw new KeyNotFoundException($"Credibility history with ID '{request.CredibilityHistoryId}' was not found.");
        }

        if (history.UserId != currentUserId)
        {
            throw new UnauthorizedAccessException("You can only request restoration for your own credibility history.");
        }

        if (history.IdempotencyKey?.StartsWith(ViolationRecord.AppealAnchorPrefix, StringComparison.Ordinal) == true)
            throw new InvalidOperationException("Use Penalty Appeals to dispute this decision.");

        if (history.PointDelta >= 0)
        {
            throw new ArgumentException("Only a credibility deduction can be restored.", nameof(request));
        }

        var restoreRequests = history.PointRestoreRequests
            .Where(item => item.RequesterUserId == currentUserId)
            .ToList();
        if (restoreRequests.Any(item =>
                string.Equals(item.Status, "approved", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("This credibility deduction has already been restored.");
        }

        if (await _credibilityRepository.HasPendingRestoreRequestAsync(
                currentUserId,
                history.HistoryId,
                cancellationToken))
        {
            throw new InvalidOperationException("A restore request for this credibility deduction is already pending.");
        }

        var restoreRequest = new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = currentUserId,
            CredibilityHistoryId = history.HistoryId,
            SupportPointHistoryId = null,
            RequestContent = content,
            Status = "pending",
            CreatedAt = DateTime.UtcNow
        };

        var created = await _credibilityRepository.AddRestoreRequestAsync(
            restoreRequest,
            cancellationToken);

        await TryNotifyAsync(
            () => _notifier!.NotifyCredibilityRestoreRequestedAsync(
                currentUserId,
                created.RestoreRequestId,
                cancellationToken,
                RestoreRequestReviewPolicy.ResolveSourceRole(history.ViolationRecord?.SourceReport)),
            NotificationConstants.CredibilityRestoreRequestedType,
            created.RestoreRequestId,
            cancellationToken);
        await PublishRestoreRequestChangedAsync(
            created.RequesterUserId,
            created.RestoreRequestId,
            "credibility",
            "created",
            created.Status,
            cancellationToken,
            RestoreRequestReviewPolicy.ResolveSourceRole(history.ViolationRecord?.SourceReport));

        return new CredibilityRestoreRequestResponseDto(
            created.RestoreRequestId,
            created.RequesterUserId,
            created.CredibilityHistoryId!.Value,
            created.RequestContent,
            created.Status,
            created.CreatedAt);
    }

    public async Task<CredibilityRestoreAccountsResponseDto> GetRestoreAccountsAsync(string role, string? status, string? search, int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(role);
        var normalizedStatus = status?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(normalizedStatus) && normalizedStatus is not ("pending" or "approved" or "rejected"))
            throw new ArgumentException("Status must be pending, approved, or rejected.", nameof(status));

        pageSize = pageSize is >= 1 and <= 100 ? pageSize : 10;
        pageNumber = Math.Clamp(pageNumber, 1, int.MaxValue / pageSize);
        var (items, count) = await _credibilityRepository.GetRestoreAccountsAsync(
            staffRole, normalizedStatus, search?.Trim(), pageNumber, pageSize, cancellationToken);
        return new(count, pageNumber, (int)Math.Ceiling((double)count / pageSize),
            items.Select(item => new CredibilityRestoreAccountDto(item.UserId, item.FullName, item.Email, item.Role, item.RequestCount, item.CredibilityCount)).ToList());
    }

    public async Task<CredibilityRestoreRequestListItemDto> GetRestoreRequestAsync(string role, Guid restoreRequestId, CancellationToken cancellationToken)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(role);
        var request = await _credibilityRepository.GetRestoreRequestByIdAsync(
            restoreRequestId, staffRole, cancellationToken)
            ?? throw new KeyNotFoundException("Restore request was not found.");
        return MapRestoreRequest(request);
    }

    public async Task<CredibilityRestoreRequestListResponseDto> GetRestoreRequestsAsync(
        string currentUserRole,
        CredibilityRestoreRequestListRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(currentUserRole);

        var normalizedStatus = request.Status?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(normalizedStatus) &&
            normalizedStatus is not ("pending" or "approved" or "rejected"))
        {
            throw new ArgumentException("Status must be pending, approved, or rejected.", nameof(request));
        }

        var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
        var pageSize = request.PageSize is < 1 or > 100 ? 10 : request.PageSize;
        var (items, totalCount) = await _credibilityRepository.GetPagedRestoreRequestsAsync(
            request.TargetUserId,
            normalizedStatus,
            pageNumber,
            pageSize,
            staffRole,
            cancellationToken);

        var mappedItems = items.Select(MapRestoreRequest).ToList();

        return new CredibilityRestoreRequestListResponseDto(
            totalCount,
            pageNumber,
            pageSize,
            (int)Math.Ceiling((double)totalCount / pageSize),
            mappedItems);
    }

    public async Task<CredibilityRestoreRequestListItemDto> ReviewRestoreRequestAsync(
        Guid reviewerStaffId,
        string currentUserRole,
        Guid restoreRequestId,
        ReviewCredibilityRestoreRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var staffRole = RestoreRequestReviewPolicy.RequireStaffRole(currentUserRole);

        if (reviewerStaffId == Guid.Empty || restoreRequestId == Guid.Empty)
        {
            throw new ArgumentException("Reviewer and restore request identifiers are required.", nameof(request));
        }

        var decision = request.Decision?.Trim().ToLowerInvariant();
        if (decision is not ("approved" or "rejected"))
        {
            throw new ArgumentException("Decision must be approved or rejected.", nameof(request));
        }

        var reviewNote = request.ReviewNote?.Trim() ?? string.Empty;
        if (reviewNote.Length is < 5 or > 1000)
        {
            throw new ArgumentException("ReviewNote must be between 5 and 1000 characters.", nameof(request));
        }

        var restoreRequest = await _credibilityRepository.GetRestoreRequestByIdAsync(restoreRequestId, staffRole, cancellationToken)
            ?? throw new KeyNotFoundException($"Restore request with ID '{restoreRequestId}' was not found.");

        if (!string.Equals(restoreRequest.Status, "pending", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("This restore request has already been reviewed.");
        }

        var history = restoreRequest.CredibilityHistory
            ?? throw new InvalidOperationException("The restore request is missing its credibility history entry.");
        if (history.IdempotencyKey?.StartsWith(ViolationRecord.AppealAnchorPrefix, StringComparison.Ordinal) == true)
        {
            if (request.RestoredPoints.HasValue)
                throw new ArgumentException("Penalty appeals restore the original deduction automatically.");
            var appeals = _penaltyAppeals ?? throw new InvalidOperationException("Penalty appeal handling is unavailable.");
            var violationId = history.ViolationRecordId ?? throw new InvalidOperationException("The appeal has no associated penalty.");
            await appeals.ReviewAsync(violationId, reviewerStaffId, staffRole,
                new(decision == "approved" ? "accepted" : "rejected", reviewNote), cancellationToken);
            var reviewedAppeal = await _credibilityRepository.GetRestoreRequestByIdAsync(restoreRequestId, staffRole, cancellationToken)
                ?? throw new KeyNotFoundException("The reviewed appeal was not found.");
            return MapRestoreRequest(reviewedAppeal);
        }
        if (history.PointDelta >= 0)
        {
            throw new InvalidOperationException("Only a credibility deduction can be restored.");
        }

        int? restoredPoints = null;
        if (decision == "approved")
        {
            var maximumRestorablePoints = history.PointDelta == int.MinValue
                ? int.MaxValue
                : Math.Abs(history.PointDelta);
            restoredPoints = request.RestoredPoints ?? maximumRestorablePoints;
            if (restoredPoints is < 1 || restoredPoints > maximumRestorablePoints)
            {
                throw new ArgumentException(
                    $"RestoredPoints must be between 1 and {maximumRestorablePoints}.",
                    nameof(request));
            }
        }

        var reviewed = await _credibilityRepository.ReviewRestoreRequestAsync(
            restoreRequestId,
            reviewerStaffId,
            staffRole,
            decision,
            restoredPoints,
            reviewNote,
            $"Credibility points restored: {reviewNote}",
            DateTime.UtcNow,
            cancellationToken);

        if (string.Equals(reviewed.Status, "approved", StringComparison.OrdinalIgnoreCase) &&
            reviewed.RestoredPoints is > 0)
        {
            var newScore = Math.Min(
                CredibilityLevels.MaximumScore,
                restoreRequest.RequesterUser.CredibilityScore + reviewed.RestoredPoints.Value);
            await NotifyLevelChangeAsync(
                reviewed.RequesterUserId,
                newScore - reviewed.RestoredPoints.Value,
                newScore,
                cancellationToken);
        }

        await TryNotifyAsync(
            () => _notifier!.NotifyCredibilityRestoreReviewedAsync(
                reviewerStaffId,
                reviewed.RequesterUserId,
                reviewed.RestoreRequestId,
                decision,
                reviewed.RestoredPoints,
                reviewNote,
                cancellationToken),
            NotificationConstants.CredibilityRestoreReviewedType,
            reviewed.RestoreRequestId,
            cancellationToken);
        await PublishRestoreRequestChangedAsync(
            reviewed.RequesterUserId,
            reviewed.RestoreRequestId,
            "credibility",
            "reviewed",
            reviewed.Status,
            cancellationToken,
            staffRole);
        if (string.Equals(reviewed.Status, "approved", StringComparison.OrdinalIgnoreCase))
        {
            await PublishCredibilityChangedAsync(
                reviewed.RequesterUserId,
                "restoration",
                reviewed.RestoreRequestId,
                cancellationToken);
        }

        return MapRestoreRequest(reviewed);
    }

    public async Task<CredibilityCheckInDto> GetCheckInStatusAsync(
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        EnsureCheckInActor(currentUserId, currentUserRole);
        var user = await _credibilityRepository.GetUserByIdAsync(currentUserId, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{currentUserId}' was not found.");
        var serverDate = GetVietnamDate();
        var latest = await _credibilityRepository.GetLatestCheckInAsync(currentUserId, cancellationToken);
        var checkedInToday = latest?.CheckInDate == serverDate;
        var streak = latest is not null && latest.CheckInDate >= serverDate.AddDays(-1)
            ? latest.StreakDays
            : 0;

        return MapCheckIn(
            serverDate,
            checkedInToday,
            streak,
            checkedInToday ? latest!.RewardPoints : 0,
            user.CredibilityScore,
            checkedInToday ? latest!.CreatedAt : null);
    }

    public async Task<CredibilityCheckInDto> CheckInAsync(
        Guid currentUserId,
        string currentUserRole,
        CancellationToken cancellationToken = default)
    {
        EnsureCheckInActor(currentUserId, currentUserRole);
        var serverDate = GetVietnamDate();
        var (checkIn, credibilityScore) = await _credibilityRepository.CheckInAsync(
            currentUserId,
            serverDate,
            CheckInRewardIntervalDays,
            CheckInBaseRewardPoints,
            CheckInMaximumStreakBonusPoints,
            CredibilityLevels.MaximumScore,
            cancellationToken);

        if (checkIn.RewardPoints > 0)
        {
            await NotifyLevelChangeAsync(
                currentUserId,
                credibilityScore - checkIn.RewardPoints,
                credibilityScore,
                cancellationToken);
        }

        await PublishCredibilityChangedAsync(
            currentUserId,
            "daily_check_in",
            checkIn.CheckInId,
            cancellationToken);

        return MapCheckIn(
            serverDate,
            checkedInToday: true,
            checkIn.StreakDays,
            checkIn.RewardPoints,
            credibilityScore,
            checkIn.CreatedAt);
    }

    private static void EnsureCheckInActor(Guid currentUserId, string currentUserRole)
    {
        var eligible = string.Equals(currentUserRole, "Customer", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(currentUserRole, "Supporter", StringComparison.OrdinalIgnoreCase);
        if (currentUserId == Guid.Empty || !eligible)
        {
            throw new UnauthorizedAccessException("Only authenticated customers or supporters can check in.");
        }
    }

    private static DateOnly GetVietnamDate()
    {
        var vietnamNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VietnamTimeZone);
        return DateOnly.FromDateTime(vietnamNow);
    }

    private static CredibilityCheckInDto MapCheckIn(
        DateOnly serverDate,
        bool checkedInToday,
        int streak,
        int rewardPoints,
        int credibilityScore,
        DateTime? checkedInAt)
    {
        var remainder = streak % CheckInRewardIntervalDays;
        var daysUntilReward = remainder == 0 ? CheckInRewardIntervalDays : CheckInRewardIntervalDays - remainder;
        var nextMilestoneNumber = (streak / CheckInRewardIntervalDays) + 1;
        var nextRewardPoints = CheckInBaseRewardPoints + Math.Min(
            nextMilestoneNumber,
            CheckInMaximumStreakBonusPoints);
        return new CredibilityCheckInDto(
            serverDate,
            checkedInToday,
            streak,
            daysUntilReward,
            nextRewardPoints,
            rewardPoints,
            credibilityScore,
            CredibilityLevels.GetLevel(credibilityScore).ToString(),
            checkedInAt);
    }

    private static CredibilityRestoreRequestListItemDto MapRestoreRequest(PointRestoreRequest item)
    {
        var history = item.CredibilityHistory
            ?? throw new InvalidOperationException("A credibility restore request is missing its history entry.");

        return new CredibilityRestoreRequestListItemDto(
            item.RestoreRequestId,
            item.RequesterUserId,
            item.RequesterUser.FullName,
            item.RequesterUser.Email,
            item.RequesterUser.UserType,
            history.HistoryId,
            history.PointDelta,
            history.BalanceAfter,
            history.Reason,
            item.RequestContent,
            item.Status,
            item.RestoredPoints,
            item.ReviewNote,
            item.CreatedAt,
            item.ReviewedAt, history.ViolationRecord?.SourceReportId,
            history.IdempotencyKey?.StartsWith(ViolationRecord.AppealAnchorPrefix, StringComparison.Ordinal) == true ? history.ViolationRecordId : null,
            history.ViolationRecord is { } violation && (violation.AppliedPermanentSuspension || violation.AppliedSuspensionMinutes > 0),
            history.ViolationRecord?.AppliedSupportPointDeduction ?? 0);
    }

    private static CredibilityHistoryDto MapCredibilityHistory(CredibilityHistory history, Guid requesterUserId)
    {
        var requesterRestoreRequests = history.PointRestoreRequests
            .Where(item => item.RequesterUserId == requesterUserId)
            .ToList();
        var latestRestoreRequest = requesterRestoreRequests
            .Where(item => string.Equals(item.Status, "approved", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefault()
            ?? requesterRestoreRequests.OrderByDescending(item => item.CreatedAt).FirstOrDefault();

        return new CredibilityHistoryDto(
            HistoryId: history.HistoryId,
            PointDelta: history.PointDelta,
            BalanceAfter: history.BalanceAfter,
            Reason: history.Reason ?? string.Empty,
            CreatedAt: history.CreatedAt,
            RestoreRequestStatus: latestRestoreRequest?.Status,
            RestoredPoints: latestRestoreRequest?.RestoredPoints,
            RestoreReviewNote: latestRestoreRequest?.ReviewNote,
            RestoreRequestedAt: latestRestoreRequest?.CreatedAt,
            RestoreReviewedAt: latestRestoreRequest?.ReviewedAt,
            PenaltyAppealId: history.PointDelta < 0 && history.IdempotencyKey?.StartsWith(ViolationRecord.AppealAnchorPrefix, StringComparison.Ordinal) == true ? history.ViolationRecordId : null);
    }

    private async Task TryNotifyAsync(
        Func<Task> notification,
        string notificationType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        if (_notifier is null) return;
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
            _logger?.LogError(
                exception,
                "Notification {NotificationType} for target {TargetId} could not be queued.",
                notificationType,
                targetId);
        }
    }

    private Task PublishCredibilityChangedAsync(
        Guid userId,
        string changeType,
        Guid? resourceId,
        CancellationToken cancellationToken)
    {
        if (_realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => _realtimePublisher.PublishCredibilityChangedAsync(
                new AccountMetricChangedDto(
                    Guid.NewGuid(), userId, changeType, resourceId, DateTime.UtcNow),
                cancellationToken),
            _logger,
            CredibilityRealtimeConstants.CredibilityChangedEvent,
            resourceId ?? userId,
            cancellationToken);
    }

    private Task NotifyLevelChangeAsync(
        Guid userId,
        int previousScore,
        int newScore,
        CancellationToken cancellationToken) =>
        _levelChangeService?.NotifyIfLevelChangedAsync(
            userId,
            previousScore,
            newScore,
            cancellationToken) ?? Task.CompletedTask;

    private Task PublishRestoreRequestChangedAsync(
        Guid requesterUserId,
        Guid restoreRequestId,
        string pointType,
        string operation,
        string status,
        CancellationToken cancellationToken,
        string staffRole)
    {
        if (_realtimePublisher is null) return Task.CompletedTask;
        return RealtimePublishHelper.TryPublishAsync(
            () => _realtimePublisher.PublishRestoreRequestChangedAsync(
                new RestoreRequestChangedDto(
                    Guid.NewGuid(), requesterUserId, restoreRequestId, pointType,
                    operation, status, DateTime.UtcNow, staffRole),
                cancellationToken),
            _logger,
            CredibilityRealtimeConstants.RestoreRequestChangedEvent,
            restoreRequestId,
            cancellationToken);
    }

}
