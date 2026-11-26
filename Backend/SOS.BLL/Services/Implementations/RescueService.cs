using SOS.BLL.Policies.Credibility;
using SOS.BLL.Mappings;
using Microsoft.Extensions.Configuration;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.Realtime;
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
    IRescueCompletionImageStorage? completionImages = null,
    ISosCompletionService? completionWorkflow = null,
    IGenericRepository<AdditionalRescueRequest>? additionalRequests = null,
    IGenericRepository<NotificationRecipient>? notificationRecipients = null,
    ISupporterCoordinationRepository? coordination = null,
    IAuthUnitOfWork? work = null,
    ICredibilitySupportRealtimePublisher? performanceRealtime = null, IConfiguration? configuration = null,
    CredibilityAccessPolicy? credibilityPolicy = null, ICredibilityAccessService? credibilityAccess = null,
    ICredibilitySupportNotifier? supporterLifecycleNotifier = null) : IRescueService
{
    private const int CompletionRewardPoints = 5;
    private const int DailyRescueRewardPointCap = 50;
    private const int PairRewardCooldownHours = 24;
    private const int RewardHistoryDays = 30;
    private static readonly TimeSpan VietnamUtcOffset = TimeSpan.FromHours(7);
    private const int MaximumCompletionImageBytes = 5 * 1024 * 1024;
    private static readonly string[] OpenAssignmentStatuses =
        ["pending", "accepted", "en_route", "arrived", "reserved", "pending_review"];
    private static readonly string[] BusyStatuses =
        ["pending", "accepted", "en_route", "arrived", "reserved"];

    public async Task<IReadOnlyList<AvailableRescueResponse>> GetAvailableAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default)
    {
        var hasRecoveryInvitation = await rescues.ExistsAsync(
            rescue => rescue.SupporterUserId == supporterUserId &&
                      rescue.DispatcherStaffId != null && rescue.Status == "pending",
            cancellationToken);
        var supporter = await EnsureEligibleSupporterAsync(
            supporterUserId, cancellationToken, hasRecoveryInvitation);
        var busyAssignment = await FindBusyAssignmentAsync(supporterUserId, cancellationToken);
        var visible = await GetDispatchedSosAsync(
            supporterUserId,
            includeClaimedPrimaryInvitations: false,
            cancellationToken);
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
        var visibleSosIds = visible.Select(request => request.SosRequestId).ToArray();
        var (cancelledAssignments, _) = await rescues.GetPageAsync(
            rescue => rescue.SupporterUserId == supporterUserId &&
                visibleSosIds.Contains(rescue.SosRequestId) &&
                (rescue.Status == "cancelled" || rescue.Status == "declined"),
            rescue => rescue.AssignedAt,
            1,
            100,
            cancellationToken);
        var blockedSosIds = cancelledAssignments
            .Where(rescue => rescue.Status is "cancelled" or "declined")
            .Select(rescue => rescue.SosRequestId)
            .ToHashSet();
        var assignmentsBySos = assignments
            .GroupBy(rescue => rescue.SosRequestId)
            .ToDictionary(group => group.Key, group => group.Last());

        if (coordination is not null &&
            await coordination.BusyAsync(supporterUserId, null, cancellationToken))
            visible = visible.Where(request => assignmentsBySos.ContainsKey(request.SosRequestId)).ToArray();

        return visible.Where(request => !blockedSosIds.Contains(request.SosRequestId)).Select(request =>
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
                ToNullableDateTimeOffset(rescue.CancelledAt),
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

    public async Task<AcceptRescueResponse> AcceptAsync(Guid supporterUserId, Guid sosRequestId,
        CancellationToken cancellationToken = default)
    {
        Func<CancellationToken, Task>? publishAccepted = null;
        var result = work is null
            ? await AcceptCoreAsync(supporterUserId, sosRequestId, cancellationToken, publish => publishAccepted = publish)
            : await work.ExecuteAsync($"coordination:supporter:{supporterUserId:N}",
                ct => AcceptCoreAsync(supporterUserId, sosRequestId, ct, publish => publishAccepted = publish), cancellationToken);
        if (publishAccepted is not null) {
            try { await publishAccepted(cancellationToken); }
            catch (Exception exception) { logger?.LogWarning(exception, "Rescue was accepted but its live notifications could not be delivered."); }
        }
        if (performanceRealtime is not null)
        {
            await RealtimePublishHelper.TryPublishAsync(
                () => performanceRealtime.PublishSupporterPerformanceChangedAsync(
                    new AccountMetricChangedDto(
                        Guid.NewGuid(),
                        supporterUserId,
                        "assignment_accepted",
                        result.RescueRequestId,
                        timeProvider.GetUtcNow().UtcDateTime),
                    cancellationToken),
                null,
                CredibilityRealtimeConstants.SupporterPerformanceChangedEvent,
                result.RescueRequestId,
                cancellationToken);
        }
        return result;
    }

    private async Task<AcceptRescueResponse> AcceptCoreAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken = default, Action<Func<CancellationToken, Task>>? deferPublication = null)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException("An SOS request is required.", nameof(sosRequestId));

        if (coordination is not null) {
            await coordination.LockSupporterAsync(supporterUserId, cancellationToken);
            await coordination.LockSosAsync(sosRequestId, cancellationToken);
            await coordination.ExpirePendingAsync(supporterUserId, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        }
        var existing = await FindOpenAssignmentAsync(
            supporterUserId,
            sosRequestId,
            cancellationToken);
        var isDispatcherRecoveryInvitation = existing?.DispatcherStaffId is not null;
        var supporter = await EnsureEligibleSupporterAsync(
            supporterUserId,
            cancellationToken,
            isDispatcherRecoveryInvitation);
        if (credibilityAccess is not null)
            await credibilityAccess.EnsureAllowedAsync(
                supporterUserId, CredibilityFeatureCodes.RescueAccept, cancellationToken);
        else
            credibilityPolicy?.EnsureAllowed(CredibilityFeatureCodes.RescueAccept, supporter.CredibilityScore,
                AccountSuspensionState.IsSuspended(supporter, timeProvider.GetUtcNow().UtcDateTime),
                AccountSuspensionState.IsActive(supporter, timeProvider.GetUtcNow().UtcDateTime));
        if (await rescues.ExistsAsync(
                rescue => rescue.SupporterUserId == supporterUserId &&
                    rescue.SosRequestId == sosRequestId &&
                    (rescue.Status == "cancelled" || rescue.Status == "declined"),
                cancellationToken))
            throw new ConflictException(
                "You already cancelled this rescue and cannot accept it again.");
        if (existing is not null && existing.Status != "pending") return ToResponse(existing);
        var busyAssignment = await FindBusyAssignmentAsync(supporterUserId, cancellationToken);
        if (busyAssignment is not null && busyAssignment.RescueRequestId != existing?.RescueRequestId)
            throw new ConflictException(
                "Finish your current rescue before accepting another SOS request.");
        if (coordination is not null &&
            await coordination.BusyAsync(supporterUserId, existing is null ? null : sosRequestId, cancellationToken))
            throw new ConflictException(
                "You already have an SOS assignment. Complete it before accepting another SOS.");

        var visible = await GetDispatchedSosAsync(
            supporterUserId,
            includeClaimedPrimaryInvitations: true,
            cancellationToken);
        if (existing?.DispatcherStaffId is null && visible.All(request => request.SosRequestId != sosRequestId))
            throw new ForbiddenException("This SOS request is not available to this Supporter.");
        var sos = await sosRequests.GetForUpdateAsync(sosRequestId, cancellationToken)
            ?? throw new KeyNotFoundException("SOS request not found.");
        if (sos.RequesterUserId == supporterUserId)
            throw new ForbiddenException("You cannot support your own SOS request.");
        if (sos.Status is not ("pending" or "active"))
            throw new ConflictException("This SOS request is no longer active.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        AdditionalRescueRequest? additionalRequest = null;
        if (existing?.DispatcherStaffId is not null) {
            var reason = SupporterEligibility.Unavailable(supporter, sos.RequesterUserId,
                sos.LastLocation ?? sos.Location, now, SupporterEligibility.Radius(configuration),
                allowProbationRecovery: isDispatcherRecoveryInvitation);
            if (reason is not null) throw new ConflictException(reason);
            if (existing.AdditionalRescueRequestId is Guid reinforcementId) {
                additionalRequest = additionalRequests is null ? null : await additionalRequests.FirstOrDefaultAsync(
                    r => r.AdditionalRescueRequestId == reinforcementId && r.SosRequestId == sosRequestId
                        && r.Status == "active" && r.ExpiresAt > now && r.AcceptedSupporterCount < r.RequestedSupporterCount,
                    cancellationToken);
                if (additionalRequest is null) throw new ConflictException("This reinforcement invitation expired or all places are filled.");
            }
        }
        else if (additionalRequests is not null && notificationRecipients is not null)
        {
            var candidate = await additionalRequests.FirstOrDefaultAsync(
                request => request.SosRequestId == sosRequestId &&
                    request.Status == "active" &&
                    request.ExpiresAt > now &&
                    request.AcceptedSupporterCount < request.RequestedSupporterCount,
                cancellationToken);
            if (candidate is not null && await notificationRecipients.ExistsAsync(
                    recipient => recipient.NotificationId == candidate.AdditionalRescueRequestId &&
                        recipient.AppUserId == supporterUserId,
                    cancellationToken))
                additionalRequest = candidate;
        }
        if (additionalRequest is null)
        {
            var primaryAssignment = await FindActivePrimaryAssignmentAsync(
                sosRequestId,
                cancellationToken);
            if (primaryAssignment is not null && primaryAssignment.RescueRequestId != existing?.RescueRequestId)
                throw new ConflictException(
                    "This SOS has already been assigned. All available support places have been filled.");
        }
        var rescue = existing ?? new RescueRequest
        {
            RescueRequestId = Guid.CreateVersion7(),
            SosRequestId = sosRequestId,
            SupporterUserId = supporterUserId,
            Status = "accepted",
            AssignedAt = now,
            RespondedAt = now,
            AdditionalRescueRequestId = additionalRequest?.AdditionalRescueRequestId
        };
        rescue.Status = "accepted";
        rescue.RespondedAt = now;
        if (existing is null) await rescues.AddAsync(rescue, cancellationToken);
        if (sos.Status == "pending") sos.Status = "active";
        try
        {
            await rescues.SaveChangesAsync(cancellationToken);
            if (additionalRequest is not null)
            {
                additionalRequest.AcceptedSupporterCount++;
                if (additionalRequest.AcceptedSupporterCount >=
                    additionalRequest.RequestedSupporterCount)
                {
                    additionalRequest.Status = "fulfilled";
                    additionalRequest.FulfilledAt = now;
                }
                additionalRequests!.Update(additionalRequest);
                await additionalRequests.SaveChangesAsync(cancellationToken);
            }
            deferPublication?.Invoke(async _ => {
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
                    if (additionalRequest is not null)
                    {
                        try
                        {
                            await lifecycleNotifications.QueueAdditionalRescueAcceptedAsync(
                                additionalRequest.RequestingSupporterUserId,
                                supporterUserId,
                                supporter.FullName,
                                sosRequestId,
                                rescue.RescueRequestId,
                                additionalRequest.AdditionalRescueRequestId,
                                additionalRequest.AcceptedSupporterCount,
                                additionalRequest.RequestedSupporterCount,
                                cancellationToken);
                        }
                        catch (Exception exception) when (exception is not OperationCanceledException)
                        {
                            logger?.LogWarning(
                                exception,
                                "Additional rescue request {AdditionalRescueRequestId} was accepted, but coordination notifications could not be queued.",
                                additionalRequest.AdditionalRescueRequestId);
                        }
                    }
                }
            });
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
            if (busyConcurrent is not null)
                throw new ConflictException(
                    "Another rescue was accepted first. Finish it before accepting a new SOS request.");
            if (await FindActivePrimaryAssignmentAsync(sosRequestId, cancellationToken) is not null)
                throw new ConflictException(
                    "This SOS has already been assigned. All available support places have been filled.");
            throw new ConflictException("This SOS response could not be recorded.");
        }
    }

    public async Task<CancelRescueResponse> CancelAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CancelRescueRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (supporterUserId == Guid.Empty || rescueRequestId == Guid.Empty)
            throw new ArgumentException("A Supporter and rescue request are required.");
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 1 or > 500)
            throw new RequestValidationException(
                "A cancellation reason is required and must not exceed 500 characters.");

        var rescue = await rescues.GetDetailAsync(
            rescueRequestId,
            supporterUserId,
            cancellationToken) ?? throw new KeyNotFoundException("Rescue request not found.");
        if (rescue.Status is not ("accepted" or "en_route" or "arrived"))
            throw new ConflictException("Only an active accepted rescue can be cancelled.");
        if (rescue.SosRequest.Status is not ("pending" or "active"))
            throw new ConflictException("This SOS request is no longer active.");

        var cancelledAt = timeProvider.GetUtcNow().UtcDateTime;
        rescue.Status = "cancelled";
        rescue.CancelReason = reason;
        rescue.CancelledAt = cancelledAt;
        rescues.Update(rescue);
        await rescues.SaveChangesAsync(cancellationToken);
        await PublishRescueStatusSafelyAsync(rescue, cancellationToken);

        var supporter = await users.GetByIdAsync([supporterUserId], cancellationToken);
        if (lifecycleNotifications is not null)
        {
            try
            {
                await lifecycleNotifications.QueueRescueCancelledAsync(
                    rescue.SosRequest.RequesterUserId,
                    supporterUserId,
                    supporter?.FullName ?? "A Supporter",
                    rescue.SosRequestId,
                    rescue.RescueRequestId,
                    reason,
                    cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger?.LogWarning(
                    exception,
                    "Rescue {RescueRequestId} was cancelled, but the requester notification could not be queued.",
                    rescue.RescueRequestId);
            }
        }

        if (additionalSupportDispatch is not null)
        {
            try
            {
                await additionalSupportDispatch.DispatchAsync(
                    rescue.SosRequest,
                    notifySupportersAndDispatchers: true,
                    notifySafetyCircle: false,
                    cancellationToken: cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger?.LogWarning(
                    exception,
                    "Rescue {RescueRequestId} was cancelled, but replacement dispatch could not be completed.",
                    rescue.RescueRequestId);
            }
        }

        return new CancelRescueResponse(
            rescue.RescueRequestId,
            rescue.SosRequestId,
            rescue.Status,
            reason,
            ToDateTimeOffset(cancelledAt));
    }

    public async Task<CreateAdditionalRescueResponse> CreateAdditionalRequestAsync(
        Guid supporterUserId,
        Guid rescueRequestId,
        CreateAdditionalRescueRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 1 or > 500)
            throw new RequestValidationException(
                "A reinforcement reason is required and must not exceed 500 characters.");
        if (request.RequestedSupporterCount is < 1 or > 2)
            throw new RequestValidationException(
                "Requested supporter count must be 1 or 2.");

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
        if (additionalRequests is null)
            throw new InvalidOperationException("Additional rescue request persistence is unavailable.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var existing = await additionalRequests.FirstOrDefaultAsync(
            item => item.RequestingRescueRequestId == rescueRequestId &&
                item.Status == "active",
            cancellationToken);
        if (existing is not null)
        {
            if (existing.ExpiresAt > now)
                throw new ConflictException("An additional rescue request is already active.");
            existing.Status = "expired";
            additionalRequests.Update(existing);
            await additionalRequests.SaveChangesAsync(cancellationToken);
        }

        var additionalRequest = new AdditionalRescueRequest
        {
            AdditionalRescueRequestId = Guid.CreateVersion7(),
            SosRequestId = rescue.SosRequestId,
            RequestingRescueRequestId = rescue.RescueRequestId,
            RequestingSupporterUserId = supporterUserId,
            Reason = reason,
            RequestedSupporterCount = request.RequestedSupporterCount,
            AcceptedSupporterCount = 0,
            Status = "active",
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(15)
        };

        var result = await additionalSupportDispatch.RequestAdditionalSupportAsync(
            rescue.SosRequest,
            additionalRequest,
            cancellationToken);
        return new CreateAdditionalRescueResponse(
            additionalRequest.AdditionalRescueRequestId,
            rescue.RescueRequestId,
            rescue.SosRequestId,
            reason,
            request.RequestedSupporterCount,
            additionalRequest.Status,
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
        if (completionWorkflow is null)
            throw new InvalidOperationException("SOS completion confirmation is unavailable.");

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
            var confirmation = await completionWorkflow.StartAsync(
                rescueRequestId,
                supporterUserId,
                imageUrl,
                cancellationToken);
            rescue.Status = "reserved";
            await PublishRescueStatusSafelyAsync(rescue, cancellationToken);
            return new SubmitRescueCompletionResponse(
                rescue.RescueRequestId,
                rescue.Status,
                imageUrl,
                confirmation.StartedAt,
                confirmation.ConfirmationId,
                confirmation.ExpiresAt);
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
        if (rescue.Status != "completed" || rescue.RewardReviewStatus != "pending")
            throw new ConflictException("This rescue reward is not waiting for review.");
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
        if (performanceRealtime is not null && persistence.AwardedPoints > 0)
        {
            await RealtimePublishHelper.TryPublishAsync(
                () => performanceRealtime.PublishSupportPointsChangedAsync(
                    new AccountMetricChangedDto(
                        Guid.NewGuid(), persistence.Rescue.SupporterUserId,
                        "rescue_reward", persistence.Rescue.RescueRequestId, reviewedAt),
                    cancellationToken),
                logger,
                CredibilityRealtimeConstants.SupportPointsChangedEvent,
                persistence.Rescue.RescueRequestId,
                cancellationToken);
        }
        if (performanceRealtime is not null &&
            persistence.SupporterLifecycleChangeType is not null)
        {
            await RealtimePublishHelper.TryPublishAsync(
                () => performanceRealtime.PublishSupporterLifecycleChangedAsync(
                    new AccountMetricChangedDto(
                        Guid.NewGuid(), persistence.Rescue.SupporterUserId,
                        persistence.SupporterLifecycleChangeType,
                        persistence.Rescue.RescueRequestId, reviewedAt),
                    cancellationToken),
                logger,
                CredibilityRealtimeConstants.SupporterLifecycleChangedEvent,
                persistence.Rescue.RescueRequestId,
                cancellationToken);
        }
        if (persistence.SupporterDemoted &&
            (supporterLifecycleNotifier is not null || performanceRealtime is not null))
        {
            var supporter = await users.GetByIdAsync(
                [persistence.Rescue.SupporterUserId], cancellationToken);
            if (supporter?.SupporterPerformance is not null)
            {
                var lifecycle = supporter.ToLifecycleSummary(reviewedAt);
                if (supporterLifecycleNotifier is not null)
                {
                    await supporterLifecycleNotifier.NotifySupporterLifecycleChangedAsync(
                        supporter.AppUserId,
                        "pending_demotion_finalized",
                        supporter.SupporterStatus,
                        supporter.SupporterPerformance.CurrentSupportPoints,
                        "The active rescue ended, so the pending Supporter demotion is now effective.",
                        lifecycle?.CooldownUntil,
                        cancellationToken);
                }
            }
        }
        return new ReviewRescueCompletionResponse(
            persistence.Rescue.RescueRequestId,
            persistence.Rescue.Status,
            persistence.Rescue.RewardReviewStatus!,
            dispatcherStaffId,
            ToDateTimeOffset(reviewedAt),
            persistence.AwardedPoints,
            note,
            persistence.PairLimitOverridden);
    }

    private async Task<AppUser> EnsureEligibleSupporterAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken,
        bool allowProbationRecovery = false)
    {
        if (supporterUserId == Guid.Empty)
            throw new ArgumentException("A Supporter account is required.", nameof(supporterUserId));
        var supporter = await users.GetByIdAsync([supporterUserId], cancellationToken)
            ?? throw new KeyNotFoundException("Supporter account not found.");
        var isActive = string.Equals(supporter.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase) &&
                       supporter.IsAvailableForSupport;
        var isRecovery = allowProbationRecovery &&
                         string.Equals(supporter.SupporterStatus, "probation", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(supporter.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) ||
            !AccountSuspensionState.IsActive(supporter, timeProvider.GetUtcNow().UtcDateTime) ||
            (!isActive && !isRecovery))
            throw new ForbiddenException("Enable support availability with an active Supporter account first.");
        return supporter;
    }

    private async Task<IReadOnlyList<ActiveSosMapResponse>> GetDispatchedSosAsync(
        Guid supporterUserId,
        bool includeClaimedPrimaryInvitations,
        CancellationToken cancellationToken)
    {
        var recipients = await notifications.GetNotificationsByRecipientAsync(
            supporterUserId,
            false,
            cancellationToken);
        HashSet<Guid>? activeAdditionalRequestIds = null;
        if (additionalRequests is not null && !includeClaimedPrimaryInvitations)
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var (activeReinforcementRequests, _) = await additionalRequests.GetPageAsync(
                request => request.Status == "active" &&
                    request.ExpiresAt > now &&
                    request.AcceptedSupporterCount < request.RequestedSupporterCount,
                request => request.CreatedAt,
                1,
                100,
                cancellationToken);
            activeAdditionalRequestIds = activeReinforcementRequests
                .Select(request => request.AdditionalRescueRequestId)
                .ToHashSet();
        }
        var primaryInvitationSosIds = recipients
            .Where(recipient =>
                recipient.Notification.NotificationType == NotificationConstants.SosAlertType &&
                recipient.Notification.TargetType == NotificationConstants.SosRequestTarget &&
                recipient.Notification.TargetId.HasValue)
            .Select(recipient => recipient.Notification.TargetId!.Value)
            .ToHashSet();
        var reinforcementInvitationSosIds = recipients
            .Where(recipient =>
                recipient.Notification.NotificationType == NotificationConstants.AdditionalRescueSupportType &&
                (activeAdditionalRequestIds is null ||
                 activeAdditionalRequestIds.Contains(recipient.NotificationId)) &&
                recipient.Notification.TargetType == NotificationConstants.SosRequestTarget &&
                recipient.Notification.TargetId.HasValue)
            .Select(recipient => recipient.Notification.TargetId!.Value)
            .ToHashSet();

        var activeRequests = await sosRequests.GetActiveAsync(cancellationToken);
        return activeRequests
            .Where(request => !request.RescueRequests.Any(rescue => rescue.SupporterUserId == supporterUserId
                && rescue.DispatcherStaffId != null && rescue.Status == "pending"))
            .Where(request =>
                request.RequesterUserId != supporterUserId &&
                (request.RescueRequests.Any(rescue =>
                     rescue.SupporterUserId == supporterUserId &&
                     OpenAssignmentStatuses.Contains(rescue.Status)) ||
                 reinforcementInvitationSosIds.Contains(request.SosRequestId) ||
                 (primaryInvitationSosIds.Contains(request.SosRequestId) &&
                  (includeClaimedPrimaryInvitations ||
                   !request.RescueRequests.Any(rescue =>
                       rescue.AdditionalRescueRequestId == null &&
                       OpenAssignmentStatuses.Contains(rescue.Status))))))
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
                        rescue.Status is "accepted" or "en_route" or "arrived" or "reserved" or "pending_review" or "completed")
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

    private Task<RescueRequest?> FindActivePrimaryAssignmentAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken) => rescues.FirstOrDefaultAsync(
        rescue => rescue.SosRequestId == sosRequestId &&
            rescue.AdditionalRescueRequestId == null &&
            OpenAssignmentStatuses.Contains(rescue.Status),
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
            rescue.ReviewNote,
            rescue.CancelReason,
            ToNullableDateTimeOffset(rescue.CancelledAt),
            rescue.AdditionalRescueRequestId);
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
            rescue.RewardReviewStatus!,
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
            warnings.Add($"This Supporter has passed the {DailyRescueRewardPointCap}-point daily review threshold.");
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
