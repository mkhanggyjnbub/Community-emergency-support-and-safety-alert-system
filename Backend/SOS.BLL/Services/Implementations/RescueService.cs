using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;

namespace SOS.BLL.Services.Implementations;

public sealed class RescueService(
    IRescueRepository rescues,
    ISosRequestRepository sosRequests,
    IUserRepository users,
    INotificationRepository notifications,
    TimeProvider timeProvider,
    ISosRealtimePublisher? realtime = null,
    INotificationService? lifecycleNotifications = null,
    ILogger<RescueService>? logger = null,
    ISosDispatchService? additionalSupportDispatch = null,
    IRescueCompletionImageStorage? completionImages = null) : IRescueService
{
    private const int CompletionRewardPoints = 10;
    private const int DailyRescueRewardPointCap = 50;
    private const int PairRewardCooldownHours = 24;
    private const int RewardHistoryDays = 30;
    private static readonly TimeSpan VietnamUtcOffset = TimeSpan.FromHours(7);
    private const int MaximumCompletionImageBytes = 5 * 1024 * 1024;
    private static readonly string[] OpenAssignmentStatuses =
        ["pending", "accepted", "en_route", "arrived", "pending_review"];
    private static readonly string[] BusyStatuses =
        ["pending", "accepted", "en_route", "arrived"];

    public async Task<IReadOnlyList<AvailableRescueResponse>> GetAvailableAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default)
    {
        var supporter = await EnsureEligibleSupporterAsync(supporterUserId, cancellationToken);
        var busyAssignment = await FindBusyAssignmentAsync(supporterUserId, cancellationToken);
        var visible = await GetDispatchedSosAsync(supporterUserId, cancellationToken);
        if (busyAssignment is not null)
            visible = visible
                .Where(request => request.SosRequestId == busyAssignment.SosRequestId)
                .ToArray();
        var (assignments, _) = await rescues.GetPageAsync(
            rescue => rescue.SupporterUserId == supporterUserId &&
                OpenAssignmentStatuses.Contains(rescue.Status),
            rescue => rescue.AssignedAt,
            1,
            100,
            cancellationToken);
        var assignmentsBySos = assignments
            .GroupBy(rescue => rescue.SosRequestId)
            .ToDictionary(group => group.Key, group => group.Last());

        return visible.Select(request =>
        {
            assignmentsBySos.TryGetValue(request.SosRequestId, out var assignment);
            return new AvailableRescueResponse(
                request.SosRequestId,
                request.DangerLevel,
                request.Status,
                request.TriggeredAt,
                ToDistanceBand(supporter.SupportLocation, request.Latitude, request.Longitude),
                assignment?.RescueRequestId,
                assignment?.Status);
        }).ToArray();
    }

    public async Task<RescueDetailResponse> GetDetailAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CancellationToken cancellationToken = default)
    {
        if (supporterUserId == Guid.Empty)
            throw new ArgumentException("A Supporter account is required.", nameof(supporterUserId));
        if (rescueRequestId == Guid.Empty)
            throw new ArgumentException("A rescue request is required.", nameof(rescueRequestId));

        var rescue = await rescues.GetDetailAsync(
            rescueRequestId,
            supporterUserId,
            cancellationToken) ?? throw new KeyNotFoundException("Rescue request not found.");
        return ToDetailResponse(rescue);
    }

    public async Task<RescueHistoryResponse> GetHistoryAsync(
        Guid supporterUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (supporterUserId == Guid.Empty)
            throw new ArgumentException("A Supporter account is required.", nameof(supporterUserId));
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100)
            throw new RequestValidationException(
                "Page must be between 1 and 1000000; pageSize must be between 1 and 100.");

        var (items, totalCount) = await rescues.GetHistoryAsync(
            supporterUserId,
            page,
            pageSize,
            cancellationToken);
        var mappedItems = items.Select(rescue =>
        {
            var sos = rescue.SosRequest;
            var requester = sos.RequesterUser;
            return new RescueHistoryItemResponse(
                rescue.RescueRequestId,
                rescue.SosRequestId,
                sos.RequesterUserId,
                requester.FullName,
                requester.AvatarUrl,
                sos.MessageSnapshot,
                sos.DangerLevel,
                sos.Status,
                rescue.Status,
                sos.Location.Y,
                sos.Location.X,
                ToDateTimeOffset(sos.TriggeredAt),
                ToDateTimeOffset(rescue.AssignedAt),
                ToNullableDateTimeOffset(rescue.RespondedAt),
                ToNullableDateTimeOffset(rescue.CompletedAt),
                rescue.CancelReason,
                rescue.CompletionImageUrl,
                ToNullableDateTimeOffset(rescue.CompletionSubmittedAt),
                ToNullableDateTimeOffset(rescue.ReviewedAt),
                rescue.ReviewNote);
        }).ToArray();

        return new RescueHistoryResponse(
            mappedItems,
            totalCount,
            page,
            pageSize,
            totalCount == 0 ? 0 : (int)Math.Ceiling((double)totalCount / pageSize));
    }

    public async Task<AcceptRescueResponse> AcceptAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken = default)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException("An SOS request is required.", nameof(sosRequestId));

        var supporter = await EnsureEligibleSupporterAsync(
            supporterUserId,
            cancellationToken);
        var existing = await FindOpenAssignmentAsync(
            supporterUserId,
            sosRequestId,
            cancellationToken);
        if (existing is not null) return ToResponse(existing);
        var busyAssignment = await FindBusyAssignmentAsync(supporterUserId, cancellationToken);
        if (busyAssignment is not null)
            throw new ConflictException(
                "Finish your current rescue before accepting another SOS request.");

        var visible = await GetDispatchedSosAsync(supporterUserId, cancellationToken);
        if (visible.All(request => request.SosRequestId != sosRequestId))
            throw new ForbiddenException("This SOS request is not available to this Supporter.");

        var sos = await sosRequests.GetForUpdateAsync(sosRequestId, cancellationToken)
            ?? throw new KeyNotFoundException("SOS request not found.");
        if (sos.RequesterUserId == supporterUserId)
            throw new ForbiddenException("You cannot support your own SOS request.");
        if (sos.Status is not ("pending" or "active"))
            throw new ConflictException("This SOS request is no longer active.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var rescue = new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = sosRequestId,
            SupporterUserId = supporterUserId,
            Status = "accepted",
            AssignedAt = now,
            RespondedAt = now
        };
        await rescues.AddAsync(rescue, cancellationToken);
        if (sos.Status == "pending") sos.Status = "active";
        try
        {
            await rescues.SaveChangesAsync(cancellationToken);
            if (realtime is not null)
            {
                try
                {
                    await realtime.PublishRescueStatusChangedAsync(
                        sosRequestId,
                        rescue.RescueRequestId,
                        rescue.Status,
                        cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger?.LogWarning(
                        exception,
                        "Rescue {RescueRequestId} was accepted, but its realtime update could not be published.",
                        rescue.RescueRequestId);
                }
            }
            if (lifecycleNotifications is not null)
            {
                try
                {
                    await lifecycleNotifications.QueueRescueAcceptedAsync(
                        sos.RequesterUserId,
                        supporterUserId,
                        supporter.FullName,
                        sosRequestId,
                        rescue.RescueRequestId,
                        cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger?.LogWarning(
                        exception,
                        "Rescue {RescueRequestId} was accepted, but the requester notification could not be queued.",
                        rescue.RescueRequestId);
                }
            }
            return ToResponse(rescue);
        }
        catch (PersistenceConflictException)
        {
            var concurrent = await FindOpenAssignmentAsync(
                supporterUserId,
                sosRequestId,
                cancellationToken);
            if (concurrent is not null) return ToResponse(concurrent);
            var busyConcurrent = await FindBusyAssignmentAsync(
                supporterUserId,
                cancellationToken);
            throw busyConcurrent is not null
                ? new ConflictException(
                    "Another rescue was accepted first. Finish it before accepting a new SOS request.")
                : new ConflictException("This SOS response could not be recorded.");
        }
    }

    public async Task<CreateAdditionalRescueResponse> CreateAdditionalRequestAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CreateAdditionalRescueRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var audience = request.Audience?.Trim().ToLowerInvariant();
        if (audience is not ("supporters" or "dispatcher" or "both"))
            throw new RequestValidationException(
                "Audience must be supporters, dispatcher, or both.");

        var rescue = await rescues.GetDetailAsync(
            rescueRequestId,
            supporterUserId,
            cancellationToken) ?? throw new KeyNotFoundException("Rescue request not found.");
        if (rescue.Status is not ("accepted" or "en_route" or "arrived"))
            throw new ConflictException(
                "Additional support can only be requested while you are actively helping.");
        if (rescue.SosRequest.Status is not ("pending" or "active"))
            throw new ConflictException("Additional support can only be requested for an active SOS.");
        if (additionalSupportDispatch is null)
            throw new InvalidOperationException("Additional rescue dispatch is unavailable.");

        var result = await additionalSupportDispatch.RequestAdditionalSupportAsync(
            rescue.SosRequest,
            rescue.RescueRequestId,
            supporterUserId,
            audience is "supporters" or "both",
            audience is "dispatcher" or "both",
            cancellationToken);
        return new CreateAdditionalRescueResponse(
            result.NotificationId,
            rescue.RescueRequestId,
            rescue.SosRequestId,
            audience,
            result.SupporterRecipientCount,
            result.DispatcherRecipientCount,
            result.RequestedAt);
    }

    public async Task<SubmitRescueCompletionResponse> SubmitCompletionAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        SubmitRescueCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (supporterUserId == Guid.Empty || rescueRequestId == Guid.Empty)
            throw new ArgumentException("A Supporter and rescue request are required.");
        if (request.ImageSizeBytes is <= 0 or > MaximumCompletionImageBytes)
            throw new RequestValidationException("Completion image must be JPG or PNG and no larger than 5 MB.");

        var rescue = await rescues.GetDetailAsync(rescueRequestId, supporterUserId, cancellationToken)
            ?? throw new KeyNotFoundException("Rescue request not found.");
        if (rescue.Status is not ("accepted" or "en_route" or "arrived"))
            throw new ConflictException("Only an active rescue can be submitted for completion review.");
        if (completionImages is null)
            throw new InvalidOperationException("Rescue completion image storage is unavailable.");

        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await request.Image.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaximumCompletionImageBytes)
                throw new RequestValidationException("Completion image cannot exceed 5 MB.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        if (buffer.Length != request.ImageSizeBytes)
            throw new RequestValidationException("Completion image size is invalid.");
        try
        {
            SOS.BLL.Validators.UpdateProfileRequestValidator.ValidateImage(
                buffer.ToArray(), request.ImageFileName, request.ImageContentType);
        }
        catch (RequestValidationException)
        {
            throw new RequestValidationException("Completion image content must match a JPG or PNG file.");
        }

        var publicId = $"rescue-completions/{supporterUserId:N}/{rescueRequestId:N}-{Guid.NewGuid():N}";
        buffer.Position = 0;
        var imageUrl = await completionImages.UploadAsync(
            publicId, buffer, request.ImageFileName, cancellationToken);
        try
        {
            var submittedAt = timeProvider.GetUtcNow().UtcDateTime;
            rescue.Status = "pending_review";
            rescue.CompletionImageUrl = imageUrl;
            rescue.CompletionSubmittedAt = submittedAt;
            rescue.DispatcherStaffId = null;
            rescue.ReviewedAt = null;
            rescue.ReviewNote = null;
            rescues.Update(rescue);
            await rescues.SaveChangesAsync(cancellationToken);
            await PublishRescueStatusSafelyAsync(rescue, cancellationToken);
            return new SubmitRescueCompletionResponse(
                rescue.RescueRequestId,
                rescue.Status,
                imageUrl,
                ToDateTimeOffset(submittedAt));
        }
        catch
        {
            try
            {
                await completionImages.DeleteAsync(publicId, CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                logger?.LogWarning(cleanupException,
                    "Rescue completion image {PublicId} could not be cleaned up.", publicId);
            }
            throw;
        }
    }

    public async Task<RescueCompletionReviewPageResponse> GetPendingReviewsAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ValidateReviewPagination(page, pageSize);
        var (items, totalCount) = await rescues.GetPendingReviewAsync(page, pageSize, cancellationToken);
        return new RescueCompletionReviewPageResponse(
            items.Select(item => ToReviewItem(item)).ToArray(),
            totalCount,
            page,
            pageSize,
            totalCount == 0 ? 0 : (int)Math.Ceiling((double)totalCount / pageSize));
    }

    public async Task<RescueCompletionReviewItemResponse> GetReviewDetailAsync(
        Guid rescueRequestId,
        CancellationToken cancellationToken = default)
    {
        if (rescueRequestId == Guid.Empty)
            throw new ArgumentException("A rescue request is required.", nameof(rescueRequestId));
        var now = timeProvider.GetUtcNow();
        var (dayStart, dayEnd) = GetVietnamDayBounds(now);
        var policyData = await rescues.GetRewardPolicyDataAsync(
            rescueRequestId,
            now.UtcDateTime.AddHours(-PairRewardCooldownHours),
            now.UtcDateTime.AddDays(-RewardHistoryDays),
            dayStart,
            dayEnd,
            cancellationToken) ?? throw new KeyNotFoundException("Rescue request not found.");
        var rescue = policyData.Rescue;
        if (rescue.CompletionImageUrl is null || rescue.CompletionSubmittedAt is null)
            throw new ConflictException("This rescue has no completion evidence.");
        return ToReviewItem(rescue, ToRewardPolicyAssessment(policyData));
    }

    public async Task<ReviewRescueCompletionResponse> ReviewCompletionAsync(
        Guid dispatcherStaffId,
        Guid rescueRequestId,
        ReviewRescueCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (dispatcherStaffId == Guid.Empty || rescueRequestId == Guid.Empty)
            throw new ArgumentException("A Dispatcher and rescue request are required.");
        var note = request.Note?.Trim();
        if (!request.Approved && string.IsNullOrWhiteSpace(note))
            throw new RequestValidationException("A rejection reason is required.");
        if (note?.Length > 1000)
            throw new RequestValidationException("Review note cannot exceed 1000 characters.");
        var overrideReason = request.OverrideReason?.Trim();
        if (request.OverridePairLimit && !request.Approved)
            throw new RequestValidationException("A pair-limit exception can only be used when approving.");
        if (overrideReason?.Length > 500)
            throw new RequestValidationException("Pair-limit exception reason cannot exceed 500 characters.");

        var now = timeProvider.GetUtcNow();
        var (dayStart, dayEnd) = GetVietnamDayBounds(now);
        var pairWindowStart = now.UtcDateTime.AddHours(-PairRewardCooldownHours);
        var policyData = await rescues.GetRewardPolicyDataAsync(
            rescueRequestId,
            pairWindowStart,
            now.UtcDateTime.AddDays(-RewardHistoryDays),
            dayStart,
            dayEnd,
            cancellationToken) ?? throw new KeyNotFoundException("Rescue request not found.");
        var assessment = ToRewardPolicyAssessment(policyData);
        if (request.Approved && assessment.DailyCapWouldBeExceeded)
            throw new ConflictException(
                $"This Supporter cannot receive more than {DailyRescueRewardPointCap} rescue points per day.");
        if (request.Approved && assessment.RequiresPairOverride && !request.OverridePairLimit)
            throw new ConflictException(
                "This Customer-Supporter pair already received a reward in the last 24 hours. Record an approved exception to continue.");
        if (request.OverridePairLimit && !assessment.RequiresPairOverride)
            throw new RequestValidationException("A pair-limit exception is not required for this review.");
        if (request.OverridePairLimit && string.IsNullOrWhiteSpace(overrideReason))
            throw new RequestValidationException("Enter a reason for the pair-limit exception.");

        var reviewedAt = now.UtcDateTime;
        SOS.DAL.Repositories.Models.RescueReviewPersistenceResult? persistence;
        try
        {
            persistence = await rescues.ReviewCompletionAsync(
                rescueRequestId,
                dispatcherStaffId,
                request.Approved,
                note,
                CompletionRewardPoints,
                DailyRescueRewardPointCap,
                pairWindowStart,
                dayStart,
                dayEnd,
                request.OverridePairLimit,
                overrideReason,
                reviewedAt,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            throw new ConflictException(exception.Message);
        }
        if (persistence is null) throw new KeyNotFoundException("Rescue request not found.");
        await PublishRescueStatusSafelyAsync(persistence.Rescue, cancellationToken);
        return new ReviewRescueCompletionResponse(
            persistence.Rescue.RescueRequestId,
            persistence.Rescue.Status,
            dispatcherStaffId,
            ToDateTimeOffset(reviewedAt),
            persistence.AwardedPoints,
            note,
            persistence.PairLimitOverridden);
    }

    private async Task<AppUser> EnsureEligibleSupporterAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken)
    {
        if (supporterUserId == Guid.Empty)
            throw new ArgumentException("A Supporter account is required.", nameof(supporterUserId));
        var supporter = await users.GetByIdAsync([supporterUserId], cancellationToken)
            ?? throw new KeyNotFoundException("Supporter account not found.");
        if (!string.Equals(supporter.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(supporter.Status, "active", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(supporter.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase) ||
            !supporter.IsAvailableForSupport)
            throw new ForbiddenException("Enable support availability with an active Supporter account first.");
        return supporter;
    }

    private async Task<IReadOnlyList<ActiveSosMapResponse>> GetDispatchedSosAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken)
    {
        var recipients = await notifications.GetNotificationsByRecipientAsync(
            supporterUserId,
            false,
            cancellationToken);
        var dispatchedSosIds = recipients
            .Where(recipient =>
                (recipient.Notification.NotificationType == NotificationConstants.SosAlertType ||
                 recipient.Notification.NotificationType == NotificationConstants.AdditionalRescueSupportType) &&
                recipient.Notification.TargetType == NotificationConstants.SosRequestTarget &&
                recipient.Notification.TargetId.HasValue)
            .Select(recipient => recipient.Notification.TargetId!.Value)
            .ToHashSet();
        if (dispatchedSosIds.Count == 0) return [];

        var activeRequests = await sosRequests.GetActiveAsync(cancellationToken);
        return activeRequests
            .Where(request => dispatchedSosIds.Contains(request.SosRequestId))
            .Select(request =>
            {
                var location = request.LastLocation ?? request.Location;
                var capturedAt = request.LastLocationCapturedAt ?? request.LocationCapturedAt;
                return new ActiveSosMapResponse
                {
                    SosRequestId = request.SosRequestId,
                    RequesterUserId = request.RequesterUserId,
                    RequesterName = request.RequesterUser.FullName,
                    Latitude = location.Y,
                    Longitude = location.X,
                    LocationAccuracyM = request.LocationAccuracyM,
                    LocationCapturedAt = ToDateTimeOffset(capturedAt),
                    DangerLevel = request.DangerLevel,
                    Status = request.Status,
                    TriggeredAt = ToDateTimeOffset(request.TriggeredAt),
                    AcceptedSupporterCount = request.RescueRequests.Count(rescue =>
                        rescue.Status is "accepted" or "en_route" or "arrived" or "pending_review" or "completed")
                };
            })
            .ToArray();
    }

    private Task<RescueRequest?> FindOpenAssignmentAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken) => rescues.FirstOrDefaultAsync(
        rescue => rescue.SupporterUserId == supporterUserId &&
            rescue.SosRequestId == sosRequestId &&
            OpenAssignmentStatuses.Contains(rescue.Status),
        cancellationToken);

    private Task<RescueRequest?> FindBusyAssignmentAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken) => rescues.FirstOrDefaultAsync(
        rescue => rescue.SupporterUserId == supporterUserId &&
            BusyStatuses.Contains(rescue.Status) &&
            (rescue.SosRequest.Status == "pending" ||
             rescue.SosRequest.Status == "active"),
        cancellationToken);

    private static AcceptRescueResponse ToResponse(RescueRequest rescue) => new(
        rescue.RescueRequestId,
        rescue.SosRequestId,
        rescue.Status,
        ToDateTimeOffset(rescue.RespondedAt ?? rescue.AssignedAt));

    private static RescueDetailResponse ToDetailResponse(RescueRequest rescue)
    {
        var sos = rescue.SosRequest;
        var location = sos.LastLocation ?? sos.Location;
        var capturedAt = sos.LastLocationCapturedAt ?? sos.LocationCapturedAt;
        return new RescueDetailResponse(
            rescue.RescueRequestId,
            rescue.SosRequestId,
            sos.RequesterUserId,
            sos.RequesterUser.FullName,
            sos.RequesterUser.AvatarUrl,
            sos.RequesterUser.PhoneNumber,
            sos.MessageSnapshot,
            location.Y,
            location.X,
            sos.LocationAccuracyM,
            ToDateTimeOffset(capturedAt),
            sos.DangerLevel,
            sos.Status,
            rescue.Status,
            ToDateTimeOffset(sos.TriggeredAt),
            ToDateTimeOffset(rescue.AssignedAt),
            ToNullableDateTimeOffset(rescue.RespondedAt),
            rescue.CompletionImageUrl,
            ToNullableDateTimeOffset(rescue.CompletionSubmittedAt),
            ToNullableDateTimeOffset(rescue.ReviewedAt),
            rescue.ReviewNote);
    }

    private static RescueCompletionReviewItemResponse ToReviewItem(
        RescueRequest rescue,
        RescueRewardPolicyAssessmentResponse? rewardPolicy = null)
    {
        var sos = rescue.SosRequest;
        var location = sos.LastLocation ?? sos.Location;
        return new RescueCompletionReviewItemResponse(
            rescue.RescueRequestId,
            rescue.SosRequestId,
            rescue.SupporterUserId,
            rescue.SupporterUser.FullName,
            sos.RequesterUserId,
            sos.RequesterUser.FullName,
            sos.DangerLevel,
            rescue.Status,
            rescue.CompletionImageUrl!,
            ToDateTimeOffset(rescue.CompletionSubmittedAt!.Value),
            ToDateTimeOffset(rescue.AssignedAt),
            ToNullableDateTimeOffset(rescue.RespondedAt),
            location.Y,
            location.X,
            ToDateTimeOffset(sos.TriggeredAt),
            ToNullableDateTimeOffset(rescue.ReviewedAt),
            rescue.ReviewNote,
            rewardPolicy);
    }

    private static RescueRewardPolicyAssessmentResponse ToRewardPolicyAssessment(
        SOS.DAL.Repositories.Models.RescueRewardPolicyData data)
    {
        var pointsRemaining = Math.Max(0, DailyRescueRewardPointCap - data.PointsAwardedToday);
        var requiresPairOverride = data.SamePairRewardsLast24Hours > 0;
        var dailyCapWouldBeExceeded = data.PointsAwardedToday + CompletionRewardPoints >
            DailyRescueRewardPointCap;
        var warnings = new List<string>();
        if (requiresPairOverride)
            warnings.Add("This Customer-Supporter pair already received a reward in the last 24 hours.");
        if (dailyCapWouldBeExceeded)
            warnings.Add($"This award would exceed the {DailyRescueRewardPointCap}-point daily limit.");
        if (data.SamePairRewardsLast30Days >= 3)
            warnings.Add($"This pair received {data.SamePairRewardsLast30Days} rewards in the last 30 days.");
        if (data.ReciprocalRewardsLast30Days > 0)
            warnings.Add("The requester and Supporter have rewarded rescue activity in both directions.");
        if (data.SupporterRewardsLast30Days >= 4 && data.DistinctRequestersLast30Days <= 2)
            warnings.Add("Most recent rewards are concentrated among two or fewer requester accounts.");

        var recentRewards = data.RecentRewards.Select(history =>
        {
            var assignment = history.RescueRequest!;
            var requester = assignment.SosRequest.RequesterUser;
            return new RescueRewardHistoryItemResponse(
                assignment.RescueRequestId,
                assignment.SosRequest.RequesterUserId,
                requester.FullName,
                history.PointDelta,
                ToDateTimeOffset(history.CreatedAt));
        }).ToArray();

        return new RescueRewardPolicyAssessmentResponse(
            CompletionRewardPoints,
            DailyRescueRewardPointCap,
            data.PointsAwardedToday,
            pointsRemaining,
            data.SamePairRewardsLast24Hours,
            ToNullableDateTimeOffset(data.LastSamePairRewardAt),
            data.SamePairRewardsLast30Days,
            data.ReciprocalRewardsLast30Days,
            data.SupporterRewardsLast30Days,
            data.DistinctRequestersLast30Days,
            requiresPairOverride,
            dailyCapWouldBeExceeded,
            warnings,
            recentRewards);
    }

    private static (DateTime Start, DateTime End) GetVietnamDayBounds(DateTimeOffset utcNow)
    {
        var localNow = utcNow.ToOffset(VietnamUtcOffset);
        var localStart = new DateTimeOffset(
            localNow.Year,
            localNow.Month,
            localNow.Day,
            0,
            0,
            0,
            VietnamUtcOffset);
        return (localStart.UtcDateTime, localStart.AddDays(1).UtcDateTime);
    }

    private static void ValidateReviewPagination(int page, int pageSize)
    {
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100)
            throw new RequestValidationException(
                "Page must be between 1 and 1000000; pageSize must be between 1 and 100.");
    }

    private async Task PublishRescueStatusSafelyAsync(
        RescueRequest rescue,
        CancellationToken cancellationToken)
    {
        if (realtime is null) return;
        try
        {
            await realtime.PublishRescueStatusChangedAsync(
                rescue.SosRequestId,
                rescue.RescueRequestId,
                rescue.Status,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Persistence already succeeded; cancellation must not make the client retry the decision.
        }
        catch (Exception exception)
        {
            logger?.LogWarning(
                exception,
                "Rescue {RescueRequestId} changed to {Status}, but its realtime update could not be published.",
                rescue.RescueRequestId,
                rescue.Status);
        }
    }

    private static string ToDistanceBand(Point? supporterLocation, double latitude, double longitude)
    {
        if (supporterLocation is null) return "Nearby";
        const double earthRadiusKm = 6371;
        static double ToRadians(double degrees) => degrees * Math.PI / 180;
        var latitudeDelta = ToRadians(latitude - supporterLocation.Y);
        var longitudeDelta = ToRadians(longitude - supporterLocation.X);
        var originLatitude = ToRadians(supporterLocation.Y);
        var destinationLatitude = ToRadians(latitude);
        var value = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2) +
            Math.Cos(originLatitude) * Math.Cos(destinationLatitude) *
            Math.Sin(longitudeDelta / 2) * Math.Sin(longitudeDelta / 2);
        value = Math.Clamp(value, 0, 1);
        var distanceKm = earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(value), Math.Sqrt(1 - value));
        return distanceKm switch
        {
            < 1 => "Within 1 km",
            < 3 => "About 1–3 km away",
            < 5 => "About 3–5 km away",
            _ => "More than 5 km away"
        };
    }

    private static DateTimeOffset ToDateTimeOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? ToNullableDateTimeOffset(DateTime? value) =>
        value.HasValue ? ToDateTimeOffset(value.Value) : null;
}
