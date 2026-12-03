using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class SosCompletionService(
    ISosCompletionRepository completions,
    INotificationRepository notifications,
    IStaffRepository staff,
    INotificationRealtimePublisher realtime,
    IRescueCompletionImageStorage images,
    INotificationPushSender? pushSender,
    TimeProvider timeProvider,
    ILogger<SosCompletionService> logger,
    ICredibilitySupportNotifier? supporterLifecycleNotifier = null,
    IUserRepository? users = null,
    ICredibilitySupportRealtimePublisher? credibilityRealtime = null) : ISosCompletionService
{
    private static readonly TimeSpan ConfirmationWindow = TimeSpan.FromMinutes(5);
    private static readonly HashSet<string> AllowedContinueReasons =
        ["support_incomplete", "condition_worsened", "supporter_left", "other"];
    private const int MaximumImageBytes = 5 * 1024 * 1024;

    public async Task<SosCompletionConfirmationResponse> StartAsync(
        Guid rescueRequestId,
        Guid supporterUserId,
        string completionImageUrl,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        SosCompletionStartResult result;
        try
        {
            result = await completions.StartAsync(
                rescueRequestId,
                supporterUserId,
                completionImageUrl,
                now,
                now.Add(ConfirmationWindow),
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            throw new ConflictException(exception.Message);
        }
        await QueueAsync(
            NotificationConstants.SosCompletionConfirmationType,
            "Confirm that your rescue is complete",
            "A Supporter marked this rescue as complete. Confirm within 5 minutes or the SOS will close automatically.",
            result.Confirmation.SosRequestId,
            [result.RequesterUserId],
            [],
            cancellationToken);
        return ToResponse(result.Confirmation);
    }

    public async Task<SosCompletionDecisionResponse> ConfirmAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        CancellationToken cancellationToken = default)
    {
        var result = await DecideAsync(
            sosRequestId, requesterUserId, false, null, null, null, cancellationToken);
        await QueueCompletionOutcomeAsync(result, cancellationToken);
        return ToDecisionResponse(result);
    }

    public async Task<SosCompletionDecisionResponse> ContinueAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        ContinueSosSupportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reason = request.Reason?.Trim() ?? string.Empty;
        var description = request.Description?.Trim();
        if (!AllowedContinueReasons.Contains(reason))
            throw new RequestValidationException("Select a valid reason for continuing the SOS.");
        if (description?.Length > 1000)
            throw new RequestValidationException("The description cannot exceed 1000 characters.");

        string? evidenceUrl = null;
        string? publicId = null;
        await using var validatedImage = await ReadOptionalImageAsync(request, cancellationToken);
        if (request.Image is not null)
        {
            publicId = $"sos-continuation/{requesterUserId:N}/{sosRequestId:N}-{Guid.NewGuid():N}";
            evidenceUrl = await images.UploadAsync(
                publicId, validatedImage!, request.ImageFileName!, cancellationToken);
        }
        try
        {
            var result = await DecideAsync(
                sosRequestId, requesterUserId, true, reason, description, evidenceUrl, cancellationToken);
            if (result.Completed)
            {
                if (publicId is not null) await TryDeleteAsync(publicId);
                await QueueCompletionOutcomeAsync(result, cancellationToken);
            }
            else
            {
                var dispatchers = await GetDispatcherIdsAsync(cancellationToken);
                await QueueAsync(
                    NotificationConstants.SosSupportContinuedType,
                    "Customer still needs support",
                    string.IsNullOrWhiteSpace(description)
                        ? $"Reason: {ReadableReason(reason)}. Continue assisting this Customer."
                        : $"Reason: {ReadableReason(reason)}. {description}",
                    sosRequestId,
                    result.SupporterUserIds,
                    dispatchers,
                    cancellationToken);
            }
            return ToDecisionResponse(result);
        }
        catch
        {
            if (publicId is not null) await TryDeleteAsync(publicId);
            throw;
        }
    }

    public async Task ProcessExpiredAsync(CancellationToken cancellationToken = default)
    {
        var results = await completions.CloseExpiredAsync(
            timeProvider.GetUtcNow().UtcDateTime, 25, cancellationToken);
        foreach (var result in results)
            await QueueCompletionOutcomeAsync(result, cancellationToken);
    }

    private async Task<SosCompletionDecisionResult> DecideAsync(
        Guid sosRequestId,
        Guid requesterUserId,
        bool needsMoreSupport,
        string? reason,
        string? description,
        string? evidenceUrl,
        CancellationToken cancellationToken)
    {
        try
        {
            return await completions.DecideAsync(
                sosRequestId,
                requesterUserId,
                needsMoreSupport,
                reason,
                description,
                evidenceUrl,
                timeProvider.GetUtcNow().UtcDateTime,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            throw new ConflictException(exception.Message);
        }
    }

    private async Task QueueCompletionOutcomeAsync(
        SosCompletionDecisionResult result,
        CancellationToken cancellationToken)
    {
        var dispatchers = await GetDispatcherIdsAsync(cancellationToken);
        var users = result.SupporterUserIds.Append(result.RequesterUserId).Distinct().ToArray();
        await QueueAsync(
            result.AutoClosed
                ? NotificationConstants.SosCompletionAutoClosedType
                : NotificationConstants.SosCompletionConfirmedType,
            result.AutoClosed ? "SOS completed automatically" : "Rescue completion confirmed",
            result.AutoClosed
                ? "The Customer did not respond within 5 minutes, so the SOS was completed automatically."
                : "The Customer confirmed that the rescue was completed.",
            result.Confirmation.SosRequestId,
            users,
            dispatchers,
            cancellationToken);
        await NotifyFinalizedDemotionsAsync(result, cancellationToken);
    }

    private async Task NotifyFinalizedDemotionsAsync(
        SosCompletionDecisionResult result,
        CancellationToken cancellationToken)
    {
        if (users is null ||
            supporterLifecycleNotifier is null && credibilityRealtime is null) return;
        foreach (var supporterUserId in result.DemotedSupporterUserIds.Distinct())
        {
            try
            {
                var supporter = await users.GetByIdAsync([supporterUserId], cancellationToken);
                if (supporter?.SupporterPerformance is null) continue;
                var lifecycle = supporter.ToLifecycleSummary(
                    timeProvider.GetUtcNow().UtcDateTime);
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
                if (credibilityRealtime is not null)
                {
                    await RealtimePublishHelper.TryPublishAsync(
                        () => credibilityRealtime.PublishSupporterLifecycleChangedAsync(
                            new AccountMetricChangedDto(
                                Guid.NewGuid(), supporter.AppUserId,
                                "pending_demotion_finalized", result.Confirmation.SosRequestId,
                                timeProvider.GetUtcNow().UtcDateTime),
                            cancellationToken),
                        logger,
                        CredibilityRealtimeConstants.SupporterLifecycleChangedEvent,
                        result.Confirmation.SosRequestId,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Could not queue finalized Supporter demotion notification for {SupporterUserId}.",
                    supporterUserId);
            }
        }
    }

    private async Task QueueAsync(
        string type,
        string title,
        string content,
        Guid sosRequestId,
        IReadOnlyCollection<Guid> userIds,
        IReadOnlyCollection<Guid> staffIds,
        CancellationToken cancellationToken)
    {
        var notification = new Notification
        {
            NotificationId = Guid.CreateVersion7(),
            NotificationType = type,
            Title = title,
            Content = content,
            TargetType = NotificationConstants.SosRequestTarget,
            TargetId = sosRequestId,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
            TargetAudiences = ["customer", "supporter", "dispatcher"],
            RecipientScope = "rescue",
            LifecycleStatus = NotificationConstants.SentStatus,
            NotificationRecipients = userIds.Distinct().Select(id => new NotificationRecipient
            {
                RecipientId = Guid.CreateVersion7(),
                AppUserId = id,
                DeliveryStatus = NotificationConstants.PendingDeliveryStatus
            }).Concat(staffIds.Distinct().Select(id => new NotificationRecipient
            {
                RecipientId = Guid.CreateVersion7(),
                StaffId = id,
                DeliveryStatus = NotificationConstants.PendingDeliveryStatus
            })).ToList()
        };
        await notifications.AddAsync(notification, cancellationToken);
        await notifications.SaveChangesAsync(cancellationToken);
        var response = new NotificationResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = type,
            Title = title,
            Summary = content,
            TargetType = NotificationConstants.SosRequestTarget,
            TargetId = sosRequestId,
            CreatedAt = notification.CreatedAt,
            IsRead = false
        };
        foreach (var userId in userIds.Distinct())
            await PublishUserSafelyAsync(userId, response, cancellationToken);
        foreach (var staffId in staffIds.Distinct())
        {
            try { await realtime.PublishToStaffAsync(staffId, response, cancellationToken); }
            catch (Exception exception) when (exception is not OperationCanceledException)
            { logger.LogWarning(exception, "Completion notification could not reach Dispatcher {StaffId}.", staffId); }
        }
        if (userIds.Count > 0 && pushSender is not null)
        {
            var tokens = await notifications.GetActivePushTokensAsync(userIds, cancellationToken);
            try
            {
                await pushSender.SendEmergencyAsync(
                    tokens, notification.NotificationId, title, content,
                    "Community SOS", "System", notification.CreatedAt,
                    type, cancellationToken, notification.TargetType, notification.TargetId);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            { logger.LogWarning(exception, "Completion push notification {NotificationId} failed.", notification.NotificationId); }
        }
    }

    private async Task PublishUserSafelyAsync(
        Guid userId, NotificationResponse response, CancellationToken cancellationToken)
    {
        try { await realtime.PublishToUserAsync(userId, response, cancellationToken); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        { logger.LogWarning(exception, "Completion notification could not reach user {UserId}.", userId); }
    }

    private async Task<Guid[]> GetDispatcherIdsAsync(CancellationToken cancellationToken) =>
        (await staff.GetStaffsAsync("Dispatcher", "active", null, cancellationToken))
            .Select(item => item.StaffId).Distinct().ToArray();

    private static SosCompletionConfirmationResponse ToResponse(SosCompletionConfirmation item) => new(
        item.ConfirmationId,
        item.InitiatedByRescueRequestId,
        item.AttemptNumber,
        item.Status,
        ToOffset(item.StartedAt),
        ToOffset(item.ExpiresAt),
        item.RespondedAt.HasValue ? ToOffset(item.RespondedAt.Value) : null,
        item.ContinueReason,
        item.ContinueDescription,
        item.ContinueEvidenceUrl);

    private static SosCompletionDecisionResponse ToDecisionResponse(SosCompletionDecisionResult result) => new(
        result.Confirmation.ConfirmationId,
        result.Confirmation.SosRequestId,
        result.Completed ? "resolved" : "active",
        result.Confirmation.Status,
        ToOffset(result.Confirmation.RespondedAt!.Value),
        result.AutoClosed);

    private static DateTimeOffset ToOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static string ReadableReason(string reason) => reason switch
    {
        "support_incomplete" => "Support is not complete",
        "condition_worsened" => "The situation became worse",
        "supporter_left" => "The Supporter left too early",
        "other" => "Other",
        _ => reason.Replace('_', ' ')
    };

    private static async Task<MemoryStream?> ReadOptionalImageAsync(
        ContinueSosSupportRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Image is null) return null;
        if (request.ImageSizeBytes is null or <= 0 or > MaximumImageBytes ||
            string.IsNullOrWhiteSpace(request.ImageFileName))
            throw new RequestValidationException("Evidence image must be JPG or PNG and no larger than 5 MB.");
        var extension = Path.GetExtension(request.ImageFileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png") ||
            request.ImageContentType is not ("image/jpeg" or "image/png"))
            throw new RequestValidationException("Evidence image must be JPG or PNG.");

        var buffer = new MemoryStream();
        try
        {
            var chunk = new byte[81920];
            int read;
            while ((read = await request.Image.ReadAsync(chunk, cancellationToken)) > 0)
            {
                if (buffer.Length + read > MaximumImageBytes)
                    throw new RequestValidationException("Evidence image cannot exceed 5 MB.");
                await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
            }
            if (buffer.Length != request.ImageSizeBytes)
                throw new RequestValidationException("Evidence image size is invalid.");
            SOS.BLL.Validators.UpdateProfileRequestValidator.ValidateImage(
                buffer.ToArray(), request.ImageFileName, request.ImageContentType);
            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            await buffer.DisposeAsync();
            throw;
        }
    }

    private async Task TryDeleteAsync(string publicId)
    {
        try { await images.DeleteAsync(publicId, CancellationToken.None); }
        catch (Exception exception) { logger.LogWarning(exception, "Unused continuation image {PublicId} could not be deleted.", publicId); }
    }
}
