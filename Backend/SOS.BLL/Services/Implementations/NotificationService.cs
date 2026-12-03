using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Notifications;
using SOS.BLL.Policies.Credibility;

namespace SOS.BLL.Services.Implementations;

public sealed class NotificationService : INotificationService, IMapModerationNotifier, ICredibilitySupportNotifier
{
    private readonly INotificationRepository _notificationRepository;
    private readonly ISafetyCircleRepository _safetyCircleRepository;
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly INotificationRealtimePublisher _realtimePublisher;
    private readonly ILogger<NotificationService> _logger;
    private readonly ProfileAddressCatalog? _addresses;
    private readonly ILoginDeviceRepository? _loginDevices;
    private readonly INotificationPushSender? _pushSender;
    private readonly TimeProvider _timeProvider;

    public NotificationService(
        INotificationRepository notificationRepository,
        ISafetyCircleRepository safetyCircleRepository,
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        INotificationRealtimePublisher realtimePublisher,
        ILogger<NotificationService> logger,
        ProfileAddressCatalog? addresses = null,
        ILoginDeviceRepository? loginDevices = null,
        INotificationPushSender? pushSender = null,
        TimeProvider? timeProvider = null)
    {
        _notificationRepository = notificationRepository;
        _safetyCircleRepository = safetyCircleRepository;
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
        _addresses = addresses;
        _loginDevices = loginDevices;
        _pushSender = pushSender;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
        Guid actorId, string loginType, CancellationToken cancellationToken = default)
    {
        var isStaff = ValidateActor(actorId, loginType);
        var recipients = await _notificationRepository.GetNotificationsByRecipientAsync(
            actorId, isStaff, cancellationToken);
        return recipients.Select(recipient => recipient.ToListResponse()).ToList();
    }

    public async Task<NotificationPageResponse<NotificationResponse>> SearchReceivedNotificationsAsync(
        Guid staffId, ReceivedNotificationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await GetManagedNotificationActorAsync(staffId, cancellationToken);
        var (page, pageSize) = NormalizePage(query.Page, query.PageSize);
        var search = NormalizeSearch(query.Search);
        var readStatus = NormalizeOption(query.ReadStatus);
        bool? isRead = readStatus switch
        {
            null => null,
            "read" => true,
            "unread" => false,
            _ => throw new RequestValidationException("ReadStatus must be all, read or unread.")
        };
        var senderActor = NormalizeAllowedOption(query.SenderActor,
            ["system", "administrator", "dispatcher", "mapmoderator", "customer", "supporter"],
            "SenderActor is invalid.");
        ValidateDateRange(query.FromDate, query.ToDate);

        var result = await _notificationRepository.SearchReceivedNotificationsAsync(
            staffId,
            new ReceivedNotificationFilter(search, isRead, query.FromDate, query.ToDate,
                senderActor, page, pageSize),
            cancellationToken);
        return ToPage(result.Items.Select(item => item.ToListResponse()).ToArray(),
            result.TotalCount, page, pageSize);
    }

    public async Task<NotificationDetailResponse?> GetNotificationDetailAsync(
        Guid notificationId, Guid actorId, string loginType,
        CancellationToken cancellationToken = default)
    {
        if (notificationId == Guid.Empty)
            throw new ArgumentException(null, nameof(notificationId));

        var isStaff = ValidateActor(actorId, loginType);
        var recipient = await _notificationRepository.GetRecipientNotificationAsync(
            notificationId, actorId, isStaff, cancellationToken);
        if (recipient is null) return null;

        if (recipient.ReadAt is null)
        {
            recipient.ReadAt = DateTime.UtcNow;
            await _notificationRepository.SaveChangesAsync(cancellationToken);
        }

        SafetyCircleJoinRequestDetailResponse? safetyCircleRequest = null;
        SafetyCircleRemovalDetailResponse? safetyCircleRemoval = null;
        var notification = recipient.Notification;
        if (!isStaff &&
            notification.NotificationType == NotificationConstants.SafetyCircleRequestType &&
            notification.TargetType == NotificationConstants.SafetyCircleMemberTarget &&
            notification.TargetId is Guid circleMemberId)
        {
            var member = await _safetyCircleRepository.GetPendingRequestAsync(
                actorId, circleMemberId, cancellationToken);
            if (member is not null)
            {
                safetyCircleRequest = new SafetyCircleJoinRequestDetailResponse
                {
                    CircleMemberId = member.CircleMemberId,
                    FullName = member.MemberUser.FullName,
                    Gender = member.MemberUser.Gender,
                    Age = CalculateAge(member.MemberUser.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)),
                    PhoneNumber = member.MemberUser.PhoneNumber,
                    AvatarUrl = member.MemberUser.AvatarUrl,
                    Status = member.Status,
                    CanReview = member.Status == "invited"
                };
            }
        }

        if (!isStaff &&
            notification.NotificationType == NotificationConstants.SafetyCircleMemberRemovedType &&
            notification.CreatedByAppUser is AppUser remover)
        {
            safetyCircleRemoval = new SafetyCircleRemovalDetailResponse
            {
                FullName = remover.FullName,
                Gender = remover.Gender,
                Age = CalculateAge(remover.DateOfBirth, DateOnly.FromDateTime(notification.CreatedAt)),
                PhoneNumber = remover.PhoneNumber,
                AvatarUrl = remover.AvatarUrl,
                RemovedAt = notification.CreatedAt
            };
        }

        var response = recipient.ToDetailResponse(DateTime.UtcNow, safetyCircleRequest, safetyCircleRemoval);
        if (!isStaff && notification.TargetId is Guid targetId)
        {
            var history = (notification.NotificationType, notification.TargetType) switch
            {
                ("report_penalty" or NotificationConstants.ViolationPenaltyAppliedType, NotificationConstants.ViolationRecordTarget)
                    => await _notificationRepository.GetPenaltyHistoryAsync(targetId, actorId, cancellationToken),
                (NotificationConstants.CredibilityPointChangedType, NotificationConstants.CredibilityHistoryTarget)
                    => await _notificationRepository.GetCredibilityDeductionAsync(targetId, actorId, cancellationToken),
                _ => null
            };
            if (history is not null && history.UserId == actorId && history.PointDelta < 0)
            {
                var requests = history.PointRestoreRequests.Where(r => r.RequesterUserId == actorId).ToArray();
                var status = requests.Any(r => r.Status == "approved") ? "approved"
                    : requests.Any(r => r.Status == "pending") ? "pending"
                    : requests.OrderByDescending(r => r.CreatedAt).FirstOrDefault()?.Status;
                response.RestorationHistory = new(history.HistoryId, history.PointDelta, history.BalanceAfter,
                    history.Reason, history.CreatedAt, status);
            }
        }
        return response;
    }

    public async Task DeleteNotificationAsync(
        Guid notificationId, Guid actorId, string loginType,
        CancellationToken cancellationToken = default)
    {
        if (notificationId == Guid.Empty)
            throw new ArgumentException(null, nameof(notificationId));

        var isStaff = ValidateActor(actorId, loginType);
        var recipient = await _notificationRepository.GetRecipientNotificationAsync(
            notificationId, actorId, isStaff, cancellationToken)
            ?? throw new KeyNotFoundException("Notification not found.");
        if (isStaff)
            recipient.IsHidden = true;
        else
            _notificationRepository.DeleteRecipient(recipient);
        await _notificationRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task<CreatedNotificationResponse> CreateManagedNotificationAsync(
        Guid staffId, CreateNotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetManagedNotificationActorAsync(staffId, cancellationToken);
        var now = UtcNow;
        var input = NormalizeManagedRequest(request, actor, now);
        var scheduled = input.ScheduledAt is not null;
        var notification = new Notification
        {
            NotificationId = Guid.CreateVersion7(),
            CreatedByStaffId = staffId,
            CreatedByStaff = actor,
            NotificationType = input.NotificationType,
            Title = input.Title,
            Content = input.Content,
            CreatedAt = now,
            LifecycleStatus = scheduled ? NotificationConstants.ScheduledStatus : NotificationConstants.ProcessingStatus,
            TargetAudiences = input.Audiences,
            RecipientScope = input.RecipientScope,
            ProvinceCode = input.ProvinceCode,
            CommuneCode = input.CommuneCode,
            ScheduledAt = input.ScheduledAt,
            ProcessingStartedAt = scheduled ? null : now,
            DeliveryAttempts = scheduled ? 0 : 1
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        // Resolve a stable recipient snapshot while the request is being validated.
        // Scheduled delivery must not depend on rebuilding the audience later in a worker scope.
        await AddResolvedRecipientsAsync(notification, input.CanonicalAddress, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);
        if (!scheduled)
            await DispatchManagedNotificationAsync(notification, cancellationToken);
        return notification.ToCreatedResponse();
    }

    public async Task<IReadOnlyList<CreatedNotificationResponse>> GetCreatedNotificationsAsync(
        Guid staffId, CancellationToken cancellationToken = default)
    {
        await GetManagedNotificationActorAsync(staffId, cancellationToken);
        var notifications = await _notificationRepository.GetCreatedNotificationsAsync(staffId, cancellationToken);
        return notifications.Select(notification => notification.ToCreatedResponse()).ToArray();
    }

    public async Task<NotificationPageResponse<CreatedNotificationResponse>> SearchCreatedNotificationsAsync(
        Guid staffId, CreatedNotificationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await GetManagedNotificationActorAsync(staffId, cancellationToken);
        var (page, pageSize) = NormalizePage(query.Page, query.PageSize);
        var search = NormalizeSearch(query.Search);
        var sendingType = NormalizeOption(query.SendingType);
        bool? isScheduled = sendingType switch
        {
            null => null,
            "immediate" => false,
            "scheduled" => true,
            _ => throw new RequestValidationException("SendingType must be all, immediate or scheduled.")
        };
        var status = NormalizeAllowedOption(query.Status,
            [NotificationConstants.ScheduledStatus, NotificationConstants.ProcessingStatus,
                NotificationConstants.SentStatus, NotificationConstants.FailedStatus],
            "Status is not supported by the notification lifecycle.");
        var dateType = NormalizeOption(query.DateType) ?? "created";
        if (dateType is not ("created" or "scheduled" or "sent"))
            throw new RequestValidationException("DateType must be created, scheduled or sent.");
        var recipientActor = NormalizeAllowedOption(query.RecipientActor,
            ["customer", "supporter", "dispatcher", "mapmoderator", "administrator"],
            "RecipientActor is invalid.");
        ValidateDateRange(query.FromDate, query.ToDate);

        var result = await _notificationRepository.SearchCreatedNotificationsAsync(
            staffId,
            new CreatedNotificationFilter(search, isScheduled, status, dateType,
                query.FromDate, query.ToDate, recipientActor, page, pageSize),
            cancellationToken);
        return ToPage(result.Items.Select(item => item.ToCreatedResponse()).ToArray(),
            result.TotalCount, page, pageSize);
    }

    public async Task<CreatedNotificationResponse?> GetCreatedNotificationAsync(
        Guid notificationId, Guid staffId, CancellationToken cancellationToken = default)
    {
        await GetManagedNotificationActorAsync(staffId, cancellationToken);
        var notification = await _notificationRepository.GetCreatedNotificationAsync(
            notificationId, staffId, false, cancellationToken);
        return notification?.ToCreatedResponse();
    }

    public async Task DeleteCreatedNotificationAsync(
        Guid notificationId, Guid staffId, CancellationToken cancellationToken = default)
    {
        if (notificationId == Guid.Empty)
            throw new ArgumentException(null, nameof(notificationId));
        await GetManagedNotificationActorAsync(staffId, cancellationToken);
        if (await _notificationRepository.DeleteCreatedNotificationAsync(
                notificationId, staffId, cancellationToken) > 0)
            return;
        if (await _notificationRepository.GetCreatedNotificationAsync(
                notificationId, staffId, false, cancellationToken) is null)
            throw new KeyNotFoundException("Notification not found.");

        throw new ConflictException("Notification delivery has already started.");
    }

    public async Task<CreatedNotificationResponse> UpdateScheduledNotificationAsync(
        Guid notificationId, Guid staffId, UpdateScheduledNotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await GetManagedNotificationActorAsync(staffId, cancellationToken);
        var notification = await _notificationRepository.GetCreatedNotificationAsync(
            notificationId, staffId, true, cancellationToken)
            ?? throw new KeyNotFoundException("Notification not found.");
        if (notification.LifecycleStatus != NotificationConstants.ScheduledStatus || notification.ProcessingStartedAt is not null)
            throw new ConflictException("Only a scheduled notification that has not started can be edited.");
        var input = NormalizeManagedRequest(request, actor, UtcNow, requireSchedule: true);
        if (!string.Equals(notification.NotificationType, input.NotificationType, StringComparison.Ordinal))
            throw new ForbiddenException("The current account cannot edit this notification type.");
        notification.Title = input.Title;
        notification.Content = input.Content;
        notification.TargetAudiences = input.Audiences;
        notification.RecipientScope = input.RecipientScope;
        notification.ProvinceCode = input.ProvinceCode;
        notification.CommuneCode = input.CommuneCode;
        notification.ScheduledAt = input.ScheduledAt;
        notification.FailureReason = null;
        await AddResolvedRecipientsAsync(
            notification, input.CanonicalAddress, cancellationToken, replaceExisting: true);
        try
        {
            await _notificationRepository.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("The scheduled notification has changed. Refresh the list and try again.");
        }
        return notification.ToCreatedResponse();
    }

    public async Task RegisterPushTokenAsync(
        Guid actorId, string loginType, Guid sessionId, RegisterPushTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty || sessionId == Guid.Empty ||
            loginType is not (AuthConstants.UserLoginType or AuthConstants.StaffLoginType))
            throw new ForbiddenException("A valid account session is required to register for push notifications.");
        var token = request.Token?.Trim() ?? string.Empty;
        if (token.Length is < 20 or > 4096)
            throw new RequestValidationException("The push notification token is invalid.");
        if (_loginDevices is null || !await _loginDevices.SetPushTokenAsync(
                sessionId, actorId, loginType == AuthConstants.StaffLoginType, token, UtcNow, cancellationToken))
            throw new KeyNotFoundException("The active login device was not found.");
    }

    public async Task UnregisterPushTokenAsync(Guid actorId, string loginType, Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        if (actorId == Guid.Empty || sessionId == Guid.Empty ||
            loginType is not (AuthConstants.UserLoginType or AuthConstants.StaffLoginType))
            throw new ForbiddenException("A valid account session is required to remove push notifications.");
        if (_loginDevices is null || !await _loginDevices.ClearPushTokenAsync(
                sessionId, actorId, loginType == AuthConstants.StaffLoginType, cancellationToken))
            throw new KeyNotFoundException("The active login device was not found.");
    }

    public async Task ProcessDueScheduledNotificationsAsync(CancellationToken cancellationToken = default)
    {
        var claimed = await _notificationRepository.ClaimDueScheduledAsync(UtcNow, 20, cancellationToken);
        foreach (var notification in claimed)
        {
            try
            {
                await DispatchManagedNotificationAsync(notification, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Scheduled notification {NotificationId} failed during delivery.", notification.NotificationId);
                notification.FailureReason = "Delivery processing failed and will be retried when eligible.";
                if (notification.DeliveryAttempts < 3)
                {
                    notification.LifecycleStatus = NotificationConstants.ScheduledStatus;
                    notification.ScheduledAt = UtcNow.AddMinutes(notification.DeliveryAttempts);
                }
                else
                {
                    notification.LifecycleStatus = NotificationConstants.FailedStatus;
                    notification.FailedAt = UtcNow;
                }
                await _notificationRepository.SaveChangesAsync(cancellationToken);
            }
        }
    }

    public async Task<NotificationResponse> QueueSafetyCircleRequestAsync(
        Guid requesterId, Guid ownerUserId, Guid circleMemberId,
        CancellationToken cancellationToken = default)
    {
        if (requesterId == Guid.Empty || ownerUserId == Guid.Empty || circleMemberId == Guid.Empty)
            throw new ArgumentException("Notification context is invalid.");

        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = requesterId,
            NotificationType = NotificationConstants.SafetyCircleRequestType,
            Title = "Safety Circle request",
            Content = "Someone requested to join your Safety Circle. Review the pending request in Safety Circle.",
            TargetType = NotificationConstants.SafetyCircleMemberTarget,
            TargetId = circleMemberId,
            CreatedAt = DateTime.UtcNow,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = ownerUserId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        return notification.ToQueuedResponse();
    }

    public async Task<NotificationResponse> NotifyMapModerationResultAsync(
        Guid reviewerStaffId,
        Guid recipientUserId,
        string targetType,
        Guid targetId,
        string targetName,
        bool approved,
        string? reviewNote = null,
        string? changeRequestType = null,
        CancellationToken cancellationToken = default)
    {
        if (reviewerStaffId == Guid.Empty || recipientUserId == Guid.Empty
            || targetId == Guid.Empty || string.IsNullOrWhiteSpace(targetName)
            || targetType is not (NotificationConstants.CheckpointTarget
                or NotificationConstants.DangerousRouteTarget))
        {
            throw new ArgumentException("Map moderation notification context is invalid.");
        }

        var itemLabel = targetType == NotificationConstants.CheckpointTarget
            ? "checkpoint"
            : "dangerous route";
        var decision = approved ? "approved" : "rejected";
        var normalizedChangeType = changeRequestType?.Trim().ToLowerInvariant();
        if (normalizedChangeType is not (null or "update" or "delete"))
            throw new ArgumentException("Map change request type is invalid.", nameof(changeRequestType));
        var note = string.IsNullOrWhiteSpace(reviewNote)
            ? string.Empty
            : $" Reviewer note: {reviewNote.Trim()}";
        var (title, content) = normalizedChangeType switch
        {
            "update" => (
                approved ? "Map update request approved" : "Map update request rejected",
                $"Your request to update the {itemLabel} '{targetName.Trim()}' was {decision}."
                + (approved ? " The approved changes are now applied." : " No changes were applied.")
                + note),
            "delete" => (
                approved ? "Map deletion request approved" : "Map deletion request rejected",
                $"Your request to delete the {itemLabel} '{targetName.Trim()}' was {decision}."
                + (approved ? " The warning has been removed from the active map." : " The warning remains active.")
                + note),
            _ => (
                approved ? "Map warning approved" : "Map warning rejected",
                $"Your {itemLabel} '{targetName.Trim()}' was {decision}.{note}")
        };
        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByStaffId = reviewerStaffId,
            NotificationType = NotificationConstants.MapModerationResultType,
            Title = title,
            Content = content,
            TargetType = targetType,
            TargetId = targetId,
            CreatedAt = UtcNow,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = recipientUserId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);
        var response = notification.ToQueuedResponse();
        await PublishUserNotificationAsync(recipientUserId, response, cancellationToken);
        return response;
    }

    public async Task NotifyMapModerationRequestAsync(
        Guid requesterUserId,
        string targetType,
        Guid targetId,
        string targetName,
        string requestType,
        CancellationToken cancellationToken = default)
    {
        var normalizedRequestType = requestType.Trim().ToLowerInvariant();
        if (requesterUserId == Guid.Empty || targetId == Guid.Empty
            || string.IsNullOrWhiteSpace(targetName)
            || targetType is not (NotificationConstants.CheckpointTarget
                or NotificationConstants.DangerousRouteTarget)
            || normalizedRequestType is not ("create" or "update" or "delete"))
        {
            throw new ArgumentException("Map moderation request notification context is invalid.");
        }

        var moderators = await _staffRepository.GetStaffsAsync(
            "MapModerator", "active", null, cancellationToken);
        var moderatorIds = moderators
            .Where(staff => string.Equals(staff.Position, "MapModerator", StringComparison.OrdinalIgnoreCase)
                && string.Equals(staff.Status, "active", StringComparison.OrdinalIgnoreCase))
            .Select(staff => staff.StaffId)
            .Distinct()
            .ToArray();
        if (moderatorIds.Length == 0) return;

        var itemLabel = targetType == NotificationConstants.CheckpointTarget
            ? "checkpoint"
            : "dangerous route";
        var actionLabel = normalizedRequestType switch
        {
            "create" => "created a new",
            "update" => "requested an update to",
            _ => "requested deletion of"
        };
        var title = normalizedRequestType switch
        {
            "create" => $"New {itemLabel} awaiting review",
            "update" => $"{itemLabel} update awaiting review",
            _ => $"{itemLabel} deletion awaiting review"
        };
        var requester = await _userRepository.FirstOrDefaultAsync(
            user => user.AppUserId == requesterUserId, cancellationToken);
        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = requesterUserId,
            CreatedByAppUser = requester,
            NotificationType = NotificationConstants.MapModerationRequestType,
            Title = title,
            Content = $"A user {actionLabel} {itemLabel} '{targetName.Trim()}'. Review the pending map request.",
            TargetType = targetType,
            TargetId = targetId,
            TargetAudiences = ["mapmoderator"],
            CreatedAt = UtcNow,
            NotificationRecipients = moderatorIds.Select(moderatorId =>
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    StaffId = moderatorId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }).ToList()
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);

        var response = notification.ToQueuedResponse();
        foreach (var moderatorId in moderatorIds)
        {
            try
            {
                await _realtimePublisher.PublishToStaffAsync(
                    moderatorId, response, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception,
                    "Map moderation request notification {NotificationId} could not be delivered to staff {RecipientId}.",
                    notificationId, moderatorId);
            }
        }
    }

    public Task NotifyCredibilityPointChangedAsync(
        Guid administratorId,
        Guid recipientUserId,
        Guid historyId,
        int pointDelta,
        int balanceAfter,
        string reason,
        CancellationToken cancellationToken = default) =>
        QueueUserDomainNotificationAsync(
            recipientUserId,
            administratorId,
            null,
            NotificationConstants.CredibilityPointChangedType,
            "Credibility score updated",
            $"Your credibility changed by {FormatSignedPoints(pointDelta)}. " +
            $"Your new score is {balanceAfter}/100. Reason: {NormalizeNotificationReason(reason)}",
            pointDelta < 0 ? NotificationConstants.CredibilityHistoryTarget : NotificationConstants.CredibilityTarget,
            pointDelta < 0 ? historyId : recipientUserId,
            cancellationToken);

    public Task NotifyCredibilityLevelChangedAsync(
        Guid recipientUserId,
        int previousScore,
        int newScore,
        string previousLevel,
        string newLevel,
        CancellationToken cancellationToken = default)
    {
        var crossedFullAccessThreshold =
            previousScore < CredibilityLevels.FullAccessMinimumScore &&
            newScore >= CredibilityLevels.FullAccessMinimumScore;
        var (title, content) = newLevel switch
        {
            nameof(CredibilityLevel.Restricted) => (
                "Your credibility is now Restricted",
                "Community contributions are heavily limited and Supporter features are unavailable until your score reaches 50."),
            nameof(CredibilityLevel.Critical) => (
                "Your credibility is now Critical",
                "Public contributions require review and Supporter features remain unavailable."),
            _ when crossedFullAccessThreshold => (
                "Your credibility restrictions have been lifted",
                "Community and Supporter features are available again."),
            nameof(CredibilityLevel.Warning) => (
                "Your credibility is now Warning",
                "Stronger restrictions were eased, but daily quotas and moderator review remain until your score reaches 90."),
            nameof(CredibilityLevel.Good) => (
                "Your credibility is now Good",
                "Most features are available with light quotas or review; full access returns at 90."),
            _ => (
                $"Your credibility level is now {newLevel}",
                $"Your credibility level changed from {previousLevel} to {newLevel}. " +
                "Your feature access status has been refreshed.")
        };

        return QueueUserDomainNotificationAsync(
            recipientUserId,
            null,
            null,
            NotificationConstants.CredibilityAccessChangedType,
            title,
            $"{content} Score changed from {previousScore} to {newScore}.",
            NotificationConstants.CredibilityTarget,
            recipientUserId,
            cancellationToken);
    }

    public Task NotifyCredibilityRestoreRequestedAsync(
        Guid requesterUserId,
        Guid restoreRequestId,
        CancellationToken cancellationToken = default,
        string staffRole = "Administrator") =>
        QueueRestoreRequestNotificationAsync(
            requesterUserId,
            NotificationConstants.CredibilityRestoreRequestedType,
            "New credibility restore request",
            "A user submitted a credibility restore request. Review the pending request.",
            NotificationConstants.PointRestoreRequestTarget,
            restoreRequestId,
            cancellationToken,
            staffRole);

    public Task NotifyCredibilityRestoreReviewedAsync(
        Guid reviewerStaffId,
        Guid requesterUserId,
        Guid restoreRequestId,
        string decision,
        int? restoredPoints,
        string reviewNote,
        CancellationToken cancellationToken = default)
    {
        var approved = string.Equals(decision, "approved", StringComparison.OrdinalIgnoreCase);
        var result = approved
            ? $"approved and {restoredPoints ?? 0} credibility point(s) were restored"
            : "rejected";
        return QueueUserDomainNotificationAsync(
            requesterUserId,
            reviewerStaffId,
            null,
            NotificationConstants.CredibilityRestoreReviewedType,
            $"Credibility restore request {(approved ? "approved" : "rejected")}",
            $"Your credibility restore request was {result}. " +
            $"Reviewer note: {NormalizeNotificationReason(reviewNote)}",
            NotificationConstants.PointRestoreRequestTarget,
            restoreRequestId,
            cancellationToken);
    }

    public Task NotifyViolationAppliedAsync(
        Guid? handledByStaffId,
        Guid recipientUserId,
        Guid violationRecordId,
        int credibilityDeduction,
        int supportPointDeduction,
        int credibilityBalance,
        int suspensionMinutes,
        bool permanentSuspension,
        string reason,
        CancellationToken cancellationToken = default,
        DateTime? appealDeadline = null, DateTime? supporterSuspendedUntil = null)
    {
        var consequences = new List<string>();
        if (credibilityDeduction > 0)
            consequences.Add($"{credibilityDeduction} credibility point(s) deducted (new score: {credibilityBalance}/100)");
        if (supportPointDeduction > 0)
            consequences.Add($"{supportPointDeduction} Support Point(s) deducted");
        if (appealDeadline is { } deadline)
        {
            if (permanentSuspension) consequences.Add($"permanent account suspension scheduled from {deadline:O}");
            else if (suspensionMinutes > 0) consequences.Add($"account suspension scheduled from {deadline:O} through {deadline.AddMinutes(suspensionMinutes):O}");
            if (supporterSuspendedUntil.HasValue) consequences.Add($"Supporter privileges suspended until {supporterSuspendedUntil:O}");
            consequences.Add($"open Penalty Appeals before {deadline:O} to appeal");
        }
        else if (permanentSuspension) consequences.Add("account permanently suspended");
        else if (suspensionMinutes > 0) consequences.Add($"account suspended for {FormatDuration(suspensionMinutes)}");
        if (consequences.Count == 0)
            consequences.Add("violation recorded with no additional point deduction");

        return QueueUserDomainNotificationAsync(
            recipientUserId,
            handledByStaffId,
            null,
            appealDeadline.HasValue ? "penalty_decision_issued" : NotificationConstants.ViolationPenaltyAppliedType,
            "A violation penalty was applied",
            $"Consequences: {string.Join("; ", consequences)}. " +
            $"Reason: {NormalizeNotificationReason(reason)}",
            NotificationConstants.ViolationRecordTarget,
            violationRecordId,
            cancellationToken);
    }

    public Task NotifySupportPointChangedAsync(
        Guid administratorId,
        Guid recipientUserId,
        Guid supportPointHistoryId,
        int pointDelta,
        int balanceAfter,
        string reason,
        CancellationToken cancellationToken = default) =>
        QueueUserDomainNotificationAsync(
            recipientUserId,
            administratorId,
            null,
            NotificationConstants.SupportPointChangedType,
            "Support Points updated",
            $"Your Support Points changed by {FormatSignedPoints(pointDelta)}. " +
            $"Your new balance is {balanceAfter}. Reason: {NormalizeNotificationReason(reason)}",
            NotificationConstants.SupportPointHistoryTarget,
            supportPointHistoryId,
            cancellationToken);

    public Task NotifySupportRestoreRequestedAsync(
        Guid requesterUserId,
        Guid restoreRequestId,
        CancellationToken cancellationToken = default,
        string staffRole = "Administrator") =>
        QueueRestoreRequestNotificationAsync(
            requesterUserId,
            NotificationConstants.SupportRestoreRequestedType,
            "New Support Point restore request",
            "A Supporter submitted a Support Point restore request. Review the pending request.",
            NotificationConstants.PointRestoreRequestTarget,
            restoreRequestId,
            cancellationToken,
            staffRole);

    public Task NotifySupportRestoreReviewedAsync(
        Guid reviewerStaffId,
        Guid requesterUserId,
        Guid restoreRequestId,
        string decision,
        int? restoredPoints,
        string reviewNote,
        CancellationToken cancellationToken = default)
    {
        var approved = string.Equals(decision, "approved", StringComparison.OrdinalIgnoreCase);
        var result = approved
            ? $"approved and {restoredPoints ?? 0} Support Point(s) were restored"
            : "rejected";
        return QueueUserDomainNotificationAsync(
            requesterUserId,
            reviewerStaffId,
            null,
            NotificationConstants.SupportRestoreReviewedType,
            $"Support Point restore request {(approved ? "approved" : "rejected")}",
            $"Your Support Point restore request was {result}. " +
            $"Reviewer note: {NormalizeNotificationReason(reviewNote)}",
            NotificationConstants.PointRestoreRequestTarget,
            restoreRequestId,
            cancellationToken);
    }

    public Task NotifySupporterLifecycleChangedAsync(
        Guid recipientUserId,
        string eventType,
        string? supporterStatus,
        int supportPoints,
        string reason,
        DateTime? cooldownUntil,
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = supporterStatus?.Trim().ToLowerInvariant();
        var (title, consequence) = normalizedStatus switch
        {
            "probation" => ("Supporter account is in probation",
                "Ready and public rescue acceptance are locked. A Dispatcher may assign controlled recovery missions."),
            "demotion_pending" => ("Supporter demotion is pending",
                "Finish or hand over current rescues. You cannot accept new missions."),
            "demoted" => ("Supporter access removed",
                "Your role is now Customer and your previous session was revoked for security."),
            "active" => ("Supporter access is active",
                "You can use Supporter features again."),
            _ => ("Supporter status changed", $"Your Supporter status is now {normalizedStatus ?? "unknown"}.")
        };
        var cooldown = cooldownUntil.HasValue
            ? $" Reinstatement is available after {cooldownUntil.Value.ToUniversalTime():O}."
            : string.Empty;
        return QueueUserDomainNotificationAsync(
            recipientUserId,
            null,
            null,
            "supporter_lifecycle_changed",
            title,
            $"{consequence} Support Points: {supportPoints}/100. " +
            $"Reason: {NormalizeNotificationReason(reason)}.{cooldown}",
            "supporter_lifecycle",
            recipientUserId,
            cancellationToken);
    }

    public async Task<NotificationResponse> QueueSafetyCircleRequestResultAsync(
        Guid ownerUserId, Guid requesterId, Guid circleMemberId, bool approved,
        CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty || requesterId == Guid.Empty || circleMemberId == Guid.Empty)
            throw new ArgumentException("Notification context is invalid.");

        var notificationId = Guid.CreateVersion7();
        var decision = approved ? "approved" : "declined";
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = ownerUserId,
            NotificationType = NotificationConstants.SafetyCircleRequestResultType,
            Title = $"Safety Circle request {decision}",
            Content = $"Your request to join the Safety Circle was {decision}.",
            TargetType = NotificationConstants.SafetyCircleMembershipTarget,
            TargetId = circleMemberId,
            CreatedAt = DateTime.UtcNow,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = requesterId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        return notification.ToQueuedResponse();
    }

    public async Task<IReadOnlyList<UserNotificationDelivery>> QueueSafetyCircleMemberJoinedAsync(
        Guid ownerUserId, Guid memberUserId, Guid circleMemberId,
        string memberName, string circleName,
        CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty || memberUserId == Guid.Empty ||
            circleMemberId == Guid.Empty || string.IsNullOrWhiteSpace(memberName) ||
            string.IsNullOrWhiteSpace(circleName))
        {
            throw new ArgumentException("Notification context is invalid.");
        }

        var createdAt = DateTime.UtcNow;
        var ownerNotification = CreateSafetyCircleMemberJoinedNotification(
            memberUserId,
            ownerUserId,
            circleMemberId,
            "New Safety Circle member",
            $"{memberName.Trim()} joined your Safety Circle.",
            createdAt);
        var memberNotification = CreateSafetyCircleMemberJoinedNotification(
            ownerUserId,
            memberUserId,
            circleMemberId,
            "You joined a Safety Circle",
            $"You joined {circleName.Trim()}.",
            createdAt);

        await _notificationRepository.AddAsync(ownerNotification, cancellationToken);
        await _notificationRepository.AddAsync(memberNotification, cancellationToken);

        return
        [
            new UserNotificationDelivery(ownerUserId, ownerNotification.ToQueuedResponse()),
            new UserNotificationDelivery(memberUserId, memberNotification.ToQueuedResponse())
        ];
    }

    private static Notification CreateSafetyCircleMemberJoinedNotification(
        Guid createdByUserId,
        Guid recipientUserId,
        Guid circleMemberId,
        string title,
        string content,
        DateTime createdAt)
    {
        var notificationId = Guid.CreateVersion7();
        return new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = createdByUserId,
            NotificationType = NotificationConstants.SafetyCircleMemberJoinedType,
            Title = title,
            Content = content,
            TargetType = NotificationConstants.SafetyCircleMembershipTarget,
            TargetId = circleMemberId,
            CreatedAt = createdAt,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = recipientUserId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
    }

    public async Task<NotificationResponse> QueueSafetyCircleMemberRemovedAsync(
        Guid ownerUserId,
        Guid removedUserId,
        Guid circleMemberId,
        string ownerName,
        string circleName,
        DateTime removedAt,
        CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty || removedUserId == Guid.Empty ||
            circleMemberId == Guid.Empty || string.IsNullOrWhiteSpace(ownerName) ||
            string.IsNullOrWhiteSpace(circleName))
        {
            throw new ArgumentException("Notification context is invalid.");
        }

        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = ownerUserId,
            NotificationType = NotificationConstants.SafetyCircleMemberRemovedType,
            Title = "Removed from Safety Circle",
            Content = $"{ownerName.Trim()} removed you from {circleName.Trim()}.",
            TargetType = NotificationConstants.SafetyCircleMembershipTarget,
            TargetId = circleMemberId,
            CreatedAt = removedAt,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = removedUserId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        return notification.ToQueuedResponse();
    }

    public async Task PublishUserNotificationAsync(
        Guid recipientUserId, NotificationResponse notification,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _realtimePublisher.PublishToUserAsync(
                recipientUserId, notification, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception,
                "Realtime notification {NotificationId} could not be delivered to {RecipientId}.",
                notification.NotificationId, recipientUserId);
        }
    }

    public async Task QueueRescueAcceptedAsync(
        Guid requesterId,
        Guid supporterId,
        string supporterName,
        Guid sosRequestId,
        Guid rescueRequestId,
        CancellationToken cancellationToken = default)
    {
        if (requesterId == Guid.Empty || supporterId == Guid.Empty ||
            sosRequestId == Guid.Empty || rescueRequestId == Guid.Empty)
        {
            throw new ArgumentException("Rescue notification context is invalid.");
        }
        if (await _notificationRepository.ExistsAsync(
                item => item.NotificationId == rescueRequestId,
                cancellationToken))
        {
            return;
        }

        var displayName = string.IsNullOrWhiteSpace(supporterName)
            ? "A Supporter"
            : supporterName.Trim();
        var notification = CreateLifecycleNotification(
            rescueRequestId,
            supporterId,
            NotificationConstants.RescueAcceptedType,
            "Your SOS has been accepted",
            $"{displayName} is responding to your SOS request.",
            sosRequestId,
            [requesterId]);
        await SaveAndPublishLifecycleAsync(
            notification,
            [requesterId],
            displayName,
            "Supporter",
            cancellationToken);
    }

    public async Task QueueRescueCancelledAsync(
        Guid requesterId,
        Guid supporterId,
        string supporterName,
        Guid sosRequestId,
        Guid rescueRequestId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (requesterId == Guid.Empty || supporterId == Guid.Empty ||
            sosRequestId == Guid.Empty || rescueRequestId == Guid.Empty)
            throw new ArgumentException("Rescue cancellation notification context is invalid.");

        var displayName = string.IsNullOrWhiteSpace(supporterName)
            ? "A Supporter"
            : supporterName.Trim();
        var normalizedReason = reason.Trim();
        var notification = CreateLifecycleNotification(
            Guid.CreateVersion7(),
            supporterId,
            NotificationConstants.RescueCancelledType,
            "A Supporter cannot continue",
            $"{displayName} cancelled their response: {normalizedReason}. The system is finding another Supporter.",
            sosRequestId,
            [requesterId]);
        await SaveAndPublishLifecycleAsync(
            notification,
            [requesterId],
            displayName,
            "Supporter",
            cancellationToken);
    }

    public async Task QueueAdditionalRescueAcceptedAsync(
        Guid requestingSupporterId,
        Guid acceptedSupporterId,
        string acceptedSupporterName,
        Guid sosRequestId,
        Guid rescueRequestId,
        Guid additionalRescueRequestId,
        int acceptedCount,
        int requestedCount,
        CancellationToken cancellationToken = default)
    {
        if (requestingSupporterId == Guid.Empty || acceptedSupporterId == Guid.Empty ||
            sosRequestId == Guid.Empty || rescueRequestId == Guid.Empty ||
            additionalRescueRequestId == Guid.Empty)
            throw new ArgumentException("Additional rescue acceptance context is invalid.");

        var dispatcherIds = (await _staffRepository.GetStaffsAsync(
                "Dispatcher", "active", null, cancellationToken))
            .Select(staff => staff.StaffId)
            .Distinct()
            .ToArray();
        var notificationId = Guid.CreateVersion7();
        var displayName = string.IsNullOrWhiteSpace(acceptedSupporterName)
            ? "A Supporter"
            : acceptedSupporterName.Trim();
        var fulfilled = acceptedCount >= requestedCount;
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = acceptedSupporterId,
            NotificationType = NotificationConstants.AdditionalRescueAcceptedType,
            Title = fulfilled
                ? "Reinforcement request fulfilled"
                : "A Supporter accepted reinforcement",
            Content = $"{displayName} accepted the reinforcement request " +
                $"({acceptedCount}/{requestedCount} assigned).",
            TargetType = NotificationConstants.SosRequestTarget,
            TargetId = sosRequestId,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
            TargetAudiences = ["supporter", "dispatcher"],
            RecipientScope = "rescue",
            LifecycleStatus = NotificationConstants.SentStatus,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = requestingSupporterId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                },
                .. dispatcherIds.Select(dispatcherId => new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    StaffId = dispatcherId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                })
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);
        var response = notification.ToQueuedResponse();
        await PublishUserNotificationAsync(requestingSupporterId, response, cancellationToken);
        foreach (var dispatcherId in dispatcherIds)
        {
            try
            {
                await _realtimePublisher.PublishToStaffAsync(
                    dispatcherId, response, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(
                    exception,
                    "Additional rescue acceptance {NotificationId} could not be delivered to Dispatcher {DispatcherId}.",
                    notificationId,
                    dispatcherId);
            }
        }
        await PushLifecycleAsync(notification, [requestingSupporterId], displayName,
            "Supporter", cancellationToken);
    }

    public async Task QueueSosClosedAsync(
        Guid requesterId,
        Guid sosRequestId,
        string reasonCode,
        string reason,
        IReadOnlyCollection<Guid>? activeSupporterIds = null,
        CancellationToken cancellationToken = default)
    {
        if (requesterId == Guid.Empty || sosRequestId == Guid.Empty)
            throw new ArgumentException("SOS cancellation notification context is invalid.");
        if (await _notificationRepository.ExistsAsync(
                item => (item.NotificationType == NotificationConstants.SosCancelledType ||
                         item.NotificationType == NotificationConstants.SosSafeType) &&
                    item.TargetType == NotificationConstants.SosRequestTarget &&
                    item.TargetId == sosRequestId,
                cancellationToken))
        {
            return;
        }

        var originalRecipientIds = await _notificationRepository.GetAppUserRecipientIdsAsync(
                sosRequestId,
                cancellationToken);
        var eligibleRecipientIds = activeSupporterIds?.ToHashSet() ?? [];
        var safetyCircleParticipantIds = await _safetyCircleRepository
            .GetAcceptedParticipantUserIdsAsync(requesterId, cancellationToken);
        eligibleRecipientIds.UnionWith(safetyCircleParticipantIds);
        var recipientIds = originalRecipientIds
            .Where(id => id != requesterId)
            .Where(eligibleRecipientIds.Contains)
            .Distinct()
            .ToArray();
        if (recipientIds.Length == 0) return;

        var notification = CreateLifecycleNotification(
            Guid.CreateVersion7(),
            requesterId,
            string.Equals(reasonCode, "safe", StringComparison.OrdinalIgnoreCase)
                ? NotificationConstants.SosSafeType
                : NotificationConstants.SosCancelledType,
            "SOS request ended",
            string.IsNullOrWhiteSpace(reason)
                ? "The requester ended this SOS request."
                : $"The requester ended this SOS request: {reason.Trim()}",
            sosRequestId,
            recipientIds);
        await SaveAndPublishLifecycleAsync(
            notification,
            recipientIds,
            "Community member",
            "Customer",
            cancellationToken);
    }

    public async Task NotifySosAsync(
        Guid requesterId, string requesterName, string? requesterPhoneNumber,
        string sosContent, Guid sosRequestId,
        bool notifySupportersAndDispatchers,
        bool notifySafetyCircle,
        CancellationToken cancellationToken = default)
    {
        if (requesterId == Guid.Empty || sosRequestId == Guid.Empty)
            throw new ArgumentException("SOS notification context is invalid.");

        if (await _notificationRepository.ExistsAsync(
                notification => notification.NotificationId == sosRequestId,
                cancellationToken))
        {
            return;
        }

        var appUserRecipientIds = new HashSet<Guid>();
        var staffRecipientIds = new HashSet<Guid>();
        if (notifySupportersAndDispatchers)
        {
            var supporters = await _userRepository.GetUsersAsync(
                "Supporter", "active", null, null, cancellationToken);
            var eligibilityAt = UtcNow;
            foreach (var supporter in supporters.Where(supporter =>
                         !AccountSuspensionState.IsSuspended(supporter, eligibilityAt) &&
                         string.Equals(supporter.SupporterStatus, "active",
                              StringComparison.OrdinalIgnoreCase) &&
                         supporter.IsAvailableForSupport))
            {
                appUserRecipientIds.Add(supporter.AppUserId);
            }

            var dispatchers = await _staffRepository.GetStaffsAsync(
                "Dispatcher", "active", null, cancellationToken);
            staffRecipientIds.UnionWith(dispatchers.Select(staff => staff.StaffId));
        }

        if (notifySafetyCircle)
        {
            var ownedCircle = await _safetyCircleRepository.GetOverviewByOwnerAsync(
                requesterId, cancellationToken);
            if (ownedCircle is not null)
            {
                foreach (var member in ownedCircle.SafetyCircleMembers.Where(
                             member => string.Equals(member.Status, "accepted",
                                 StringComparison.OrdinalIgnoreCase)))
                {
                    appUserRecipientIds.Add(member.MemberUserId);
                }
            }

            var memberships = await _safetyCircleRepository.GetMembershipsByUserAsync(
                requesterId, cancellationToken);
            foreach (var membership in memberships.Where(member =>
                         string.Equals(member.Status, "accepted",
                             StringComparison.OrdinalIgnoreCase)))
            {
                appUserRecipientIds.Add(membership.Circle.OwnerUserId);
                foreach (var member in membership.Circle.SafetyCircleMembers.Where(
                             member => string.Equals(member.Status, "accepted",
                                 StringComparison.OrdinalIgnoreCase)))
                {
                    appUserRecipientIds.Add(member.MemberUserId);
                }
            }
        }

        appUserRecipientIds.Remove(requesterId);
        if (appUserRecipientIds.Count == 0 && staffRecipientIds.Count == 0) return;

        var displayName = string.IsNullOrWhiteSpace(requesterName)
            ? "Unknown"
            : requesterName.Trim();
        var displayPhoneNumber = string.IsNullOrWhiteSpace(requesterPhoneNumber)
            ? "Not provided"
            : requesterPhoneNumber.Trim();
        var displayContent = string.IsNullOrWhiteSpace(sosContent)
            ? "No content provided"
            : sosContent.Trim();
        var notification = new Notification
        {
            // The SOS request ID makes retrying notification creation idempotent.
            NotificationId = sosRequestId,
            CreatedByAppUserId = requesterId,
            NotificationType = NotificationConstants.SosAlertType,
            Title = $"Name: {displayName}",
            Content = $"Phone: {displayPhoneNumber}\nContent: {displayContent}",
            TargetType = NotificationConstants.SosRequestTarget,
            TargetId = sosRequestId,
            CreatedAt = DateTime.UtcNow,
            NotificationRecipients = appUserRecipientIds.Select(recipientId =>
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = sosRequestId,
                    AppUserId = recipientId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                })
                .Concat(staffRecipientIds.Select(recipientId =>
                    new NotificationRecipient
                    {
                        RecipientId = Guid.CreateVersion7(),
                        NotificationId = sosRequestId,
                        StaffId = recipientId,
                        DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                        IsHidden = false
                    }))
                .ToList()
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);

        var response = notification.ToQueuedResponse();
        foreach (var recipientId in appUserRecipientIds)
        {
            try
            {
                await _realtimePublisher.PublishToUserAsync(
                    recipientId, response, cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception,
                    "SOS notification {NotificationId} could not be delivered to {RecipientId}.",
                    notification.NotificationId, recipientId);
            }
        }

        foreach (var recipientId in staffRecipientIds)
        {
            try
            {
                await _realtimePublisher.PublishToStaffAsync(
                    recipientId, response, cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception,
                    "SOS notification {NotificationId} could not be delivered to staff {RecipientId}.",
                    notification.NotificationId, recipientId);
            }
        }
        if (_pushSender is not null && appUserRecipientIds.Count > 0)
        {
            try
            {
                var tokens = await _notificationRepository.GetActivePushTokensAsync(appUserRecipientIds, cancellationToken);
                if (tokens.Count > 0)
                    await _pushSender.SendEmergencyAsync(tokens, notification.NotificationId,
                        notification.Title, notification.Content, displayName, "Customer",
                        notification.CreatedAt, notification.NotificationType, cancellationToken,
                        notification.TargetType, notification.TargetId);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "SOS notification {NotificationId} was saved but FCM delivery failed.",
                    notification.NotificationId);
            }
        }
    }

    private static Notification CreateLifecycleNotification(
        Guid notificationId,
        Guid createdByUserId,
        string type,
        string title,
        string content,
        Guid sosRequestId,
        IReadOnlyCollection<Guid> recipientIds) => new()
    {
        NotificationId = notificationId,
        CreatedByAppUserId = createdByUserId,
        NotificationType = type,
        Title = title,
        Content = content,
        TargetType = NotificationConstants.SosRequestTarget,
        TargetId = sosRequestId,
        CreatedAt = DateTime.UtcNow,
        NotificationRecipients = recipientIds.Select(recipientId =>
            new NotificationRecipient
            {
                RecipientId = Guid.CreateVersion7(),
                NotificationId = notificationId,
                AppUserId = recipientId,
                DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                IsHidden = false
            }).ToList()
    };

    private async Task SaveAndPublishLifecycleAsync(
        Notification notification,
        IReadOnlyCollection<Guid> recipientIds,
        string senderName,
        string senderRole,
        CancellationToken cancellationToken)
    {
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);
        var response = new NotificationResponse
        {
            NotificationId = notification.NotificationId,
            NotificationType = notification.NotificationType,
            Title = notification.Title,
            Summary = notification.Content,
            SenderName = senderName,
            SenderRole = senderRole,
            TargetType = notification.TargetType,
            TargetId = notification.TargetId,
            CreatedAt = notification.CreatedAt,
            IsRead = false
        };
        foreach (var recipientId in recipientIds)
        {
            try
            {
                await _realtimePublisher.PublishToUserAsync(
                    recipientId,
                    response,
                    cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(
                    exception,
                    "Lifecycle notification {NotificationId} could not be delivered to {RecipientId}.",
                    notification.NotificationId,
                    recipientId);
            }
        }
        await PushLifecycleAsync(notification, recipientIds, senderName, senderRole,
            cancellationToken);
    }

    private async Task PushLifecycleAsync(Notification notification,
        IReadOnlyCollection<Guid> recipientIds, string senderName, string senderRole,
        CancellationToken cancellationToken)
    {
        if (_pushSender is null || recipientIds.Count == 0) return;
        try
        {
            var tokens = await _notificationRepository.GetActivePushTokensAsync(
                recipientIds, cancellationToken);
            if (tokens.Count == 0)
            {
                _logger.LogInformation("No active FCM token for lifecycle notification {NotificationId}.",
                    notification.NotificationId);
                return;
            }
            var result = await _pushSender.SendEmergencyAsync(tokens,
                notification.NotificationId, notification.Title, notification.Content,
                senderName, senderRole, notification.CreatedAt,
                notification.NotificationType, cancellationToken,
                notification.TargetType, notification.TargetId);
            if (result.FailedCount > 0)
                _logger.LogWarning("FCM rejected {FailedCount} lifecycle push requests for {NotificationId}: {Reason}",
                    result.FailedCount, notification.NotificationId, result.Error);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception,
                "Lifecycle notification {NotificationId} was saved but FCM delivery failed.",
                notification.NotificationId);
        }
    }

    private async Task<Staff> GetManagedNotificationActorAsync(
        Guid staffId, CancellationToken cancellationToken)
    {
        if (staffId == Guid.Empty) throw new ArgumentException(null, nameof(staffId));
        var staff = await _staffRepository.FirstOrDefaultAsync(
            item => item.StaffId == staffId, cancellationToken)
            ?? throw new KeyNotFoundException("Staff account not found.");
        if (!string.Equals(staff.Status, AuthConstants.ActiveStatus, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("The staff account is not active.");
        if (!string.Equals(staff.Position, "Administrator", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(staff.Position, "Dispatcher", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("Only Administrators and Dispatchers can create notifications.");
        return staff;
    }

    private ManagedNotificationInput NormalizeManagedRequest(
        CreateNotificationRequest request, Staff actor, DateTime now, bool requireSchedule = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new List<string>();
        var title = request.Title?.Trim() ?? string.Empty;
        var content = request.Content?.Trim() ?? string.Empty;
        if (title.Length is < 1 or > 150) errors.Add("Title is required and must not exceed 150 characters.");
        if (content.Length is < 1 or > 4000) errors.Add("Content is required and must not exceed 4000 characters.");

        var audiences = (request.TargetAudiences ?? []).Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim().ToLowerInvariant()).Distinct(StringComparer.Ordinal).ToArray();
        var administrator = string.Equals(actor.Position, "Administrator", StringComparison.OrdinalIgnoreCase);
        var allowed = administrator
            ? new HashSet<string>(["staff", "customer", "supporter"], StringComparer.Ordinal)
            : new HashSet<string>(["customer", "supporter"], StringComparer.Ordinal);
        if (audiences.Length == 0) errors.Add("Select at least one target audience.");
        if (audiences.Any(audience => !allowed.Contains(audience)))
            errors.Add(administrator
                ? "Administrator audiences must be Staff, Customer or Supporter."
                : "Dispatchers can notify only Customers and Supporters.");

        var scope = request.RecipientScope?.Trim().ToLowerInvariant() ?? NotificationConstants.AllLocationsScope;
        AddressSelection? selection = null;
        if (scope == NotificationConstants.ByLocationScope)
        {
            selection = string.IsNullOrWhiteSpace(request.CommuneCode)
                ? _addresses?.ResolveProvince(request.ProvinceCode)
                : _addresses?.Resolve(request.ProvinceCode, request.CommuneCode);
            if (selection is null)
                errors.Add("Select a valid province and, optionally, a commune from the address catalog.");
        }
        else if (scope != NotificationConstants.AllLocationsScope)
        {
            errors.Add("Recipient scope must be all or by_location.");
        }
        else if (!string.IsNullOrWhiteSpace(request.ProvinceCode) || !string.IsNullOrWhiteSpace(request.CommuneCode))
        {
            errors.Add("Province and commune are used only with the by_location scope.");
        }

        DateTime? scheduledAt = null;
        if (request.ScheduledAt is DateTime requestedSchedule)
        {
            if (requestedSchedule.Kind == DateTimeKind.Unspecified)
                errors.Add("ScheduledAt must include a UTC offset.");
            else
            {
                scheduledAt = requestedSchedule.ToUniversalTime();
                if (scheduledAt <= now) errors.Add("ScheduledAt must be in the future.");
            }
        }
        else if (requireSchedule)
        {
            errors.Add("ScheduledAt is required when editing a scheduled notification.");
        }

        if (errors.Count > 0) throw new RequestValidationException(errors);
        return new ManagedNotificationInput(
            administrator ? NotificationConstants.NormalType : NotificationConstants.EmergencyType,
            title, content, audiences, scope,
            selection?.ProvinceCode, selection?.CommuneCode, selection?.CanonicalAddress, scheduledAt);
    }

    private async Task AddResolvedRecipientsAsync(
        Notification notification, string? canonicalAddress,
        CancellationToken cancellationToken, bool replaceExisting = false)
    {
        if (!replaceExisting && notification.NotificationRecipients.Count > 0) return;
        var targets = await _notificationRepository.ResolveTargetsAsync(
            notification.TargetAudiences,
            notification.ProvinceCode,
            notification.CommuneCode,
            canonicalAddress ?? ResolveCanonicalAddress(notification),
            cancellationToken);
        var userIds = targets.AppUserIds.Distinct().ToArray();
        var includeCreator = string.Equals(notification.TargetType, "credibility_restriction_rule", StringComparison.Ordinal);
        var staffIds = targets.StaffIds
            .Where(staffId => includeCreator || staffId != notification.CreatedByStaffId)
            .Distinct()
            .ToArray();
        if (userIds.Length == 0 && staffIds.Length == 0)
            throw new RequestValidationException("No active eligible recipients match the selected audience and location.");

        if (replaceExisting)
        {
            var desiredUserIds = userIds.ToHashSet();
            var desiredStaffIds = staffIds.ToHashSet();
            foreach (var recipient in notification.NotificationRecipients.Where(recipient =>
                         recipient.AppUserId is Guid userId && !desiredUserIds.Contains(userId) ||
                         recipient.StaffId is Guid staffId && !desiredStaffIds.Contains(staffId)).ToArray())
                notification.NotificationRecipients.Remove(recipient);
        }

        var existingUserIds = notification.NotificationRecipients
            .Where(recipient => recipient.AppUserId.HasValue)
            .Select(recipient => recipient.AppUserId!.Value)
            .ToHashSet();
        var existingStaffIds = notification.NotificationRecipients
            .Where(recipient => recipient.StaffId.HasValue)
            .Select(recipient => recipient.StaffId!.Value)
            .ToHashSet();
        foreach (var userId in userIds.Where(userId => !existingUserIds.Contains(userId)))
            notification.NotificationRecipients.Add(new NotificationRecipient
            {
                RecipientId = Guid.CreateVersion7(),
                NotificationId = notification.NotificationId,
                AppUserId = userId,
                DeliveryStatus = NotificationConstants.PendingDeliveryStatus
            });
        foreach (var staffId in staffIds.Where(staffId => !existingStaffIds.Contains(staffId)))
            notification.NotificationRecipients.Add(new NotificationRecipient
            {
                RecipientId = Guid.CreateVersion7(),
                NotificationId = notification.NotificationId,
                StaffId = staffId,
                DeliveryStatus = NotificationConstants.PendingDeliveryStatus
            });
    }

    private async Task DispatchManagedNotificationAsync(
        Notification notification, CancellationToken cancellationToken)
    {
        await AddResolvedRecipientsAsync(notification, ResolveCanonicalAddress(notification), cancellationToken);
        // Persist recipient rows before any external delivery attempt. Unique recipient indexes make retries idempotent.
        await _notificationRepository.SaveChangesAsync(cancellationToken);
        var response = notification.ToQueuedResponse();
        foreach (var recipient in notification.NotificationRecipients.Where(item =>
                     item.DeliveryStatus == NotificationConstants.PendingDeliveryStatus))
        {
            try
            {
                if (recipient.AppUserId is Guid userId)
                    await _realtimePublisher.PublishToUserAsync(userId, response, cancellationToken);
                else if (recipient.StaffId is Guid staffId)
                    await _realtimePublisher.PublishToStaffAsync(staffId, response, cancellationToken);
                recipient.DeliveryStatus = NotificationConstants.DispatchedDeliveryStatus;
                recipient.DeliveredAt = UtcNow;
                recipient.LastError = null;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                recipient.DeliveryStatus = NotificationConstants.FailedDeliveryStatus;
                recipient.LastError = "Realtime dispatch failed; the notification remains available in the inbox.";
                _logger.LogWarning(exception,
                    "Realtime dispatch failed for managed notification {NotificationId} recipient {RecipientId}.",
                    notification.NotificationId, recipient.RecipientId);
            }
        }

        if (notification.NotificationType == NotificationConstants.EmergencyType)
        {
            var userIds = notification.NotificationRecipients
                .Where(item => item.AppUserId.HasValue).Select(item => item.AppUserId!.Value).Distinct().ToArray();
            var tokens = await _notificationRepository.GetActivePushTokensAsync(userIds, cancellationToken);
            if (_pushSender is not null)
            {
                try
                {
                    var push = await _pushSender.SendEmergencyAsync(tokens, notification.NotificationId,
                        notification.Title, notification.Content,
                        notification.CreatedByStaff?.FullName ?? "Community SOS",
                        notification.CreatedByStaff?.Position ?? "System",
                        notification.CreatedAt,
                        NotificationConstants.EmergencyType,
                        cancellationToken, notification.TargetType, notification.TargetId);
                    if (push.FailedCount > 0)
                        _logger.LogWarning("Emergency notification {NotificationId}: {AcceptedCount} push requests accepted and {FailedCount} failed. FCM acceptance does not confirm device receipt.",
                            notification.NotificationId, push.AcceptedCount, push.FailedCount);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogWarning(exception,
                        "Emergency notification {NotificationId} remains in the inbox, but push dispatch could not be requested.",
                        notification.NotificationId);
                }
            }
        }

        notification.LifecycleStatus = NotificationConstants.SentStatus;
        notification.SentAt = UtcNow;
        notification.FailedAt = null;
        notification.FailureReason = null;
        await _notificationRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task QueueUserDomainNotificationAsync(
        Guid recipientUserId,
        Guid? createdByStaffId,
        Guid? createdByAppUserId,
        string notificationType,
        string title,
        string content,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        if (recipientUserId == Guid.Empty || targetId == Guid.Empty)
            throw new ArgumentException("Domain notification context is invalid.");

        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByStaffId = createdByStaffId,
            CreatedByAppUserId = createdByAppUserId,
            NotificationType = notificationType,
            Title = title,
            Content = content,
            TargetType = targetType,
            TargetId = targetId,
            CreatedAt = UtcNow,
            LifecycleStatus = NotificationConstants.SentStatus,
            SentAt = UtcNow,
            NotificationRecipients =
            [
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    AppUserId = recipientUserId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }
            ]
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);
        await PublishUserNotificationAsync(
            recipientUserId,
            notification.ToQueuedResponse(),
            cancellationToken);
    }

    private async Task QueueRestoreRequestNotificationAsync(
        Guid requesterUserId,
        string notificationType,
        string title,
        string content,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken,
        string staffRole)
    {
        if (requesterUserId == Guid.Empty || targetId == Guid.Empty)
            throw new ArgumentException("Domain notification context is invalid.");

        var reviewers = await _staffRepository.GetStaffsAsync(
            staffRole,
            "active",
            null,
            cancellationToken);
        var reviewerIds = reviewers
            .Where(staff =>
                string.Equals(staff.Position, staffRole, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(staff.Status, "active", StringComparison.OrdinalIgnoreCase))
            .Select(staff => staff.StaffId)
            .Distinct()
            .ToArray();
        if (reviewerIds.Length == 0)
        {
            _logger.LogWarning(
                "No active reviewer could receive {NotificationType} for target {TargetId}.",
                notificationType,
                targetId);
            return;
        }

        var requester = await _userRepository.FirstOrDefaultAsync(
            user => user.AppUserId == requesterUserId,
            cancellationToken);
        var notificationId = Guid.CreateVersion7();
        var notification = new Notification
        {
            NotificationId = notificationId,
            CreatedByAppUserId = requesterUserId,
            CreatedByAppUser = requester,
            NotificationType = notificationType,
            Title = title,
            Content = content,
            TargetType = targetType,
            TargetId = targetId,
            TargetAudiences = [staffRole.ToLowerInvariant()],
            CreatedAt = UtcNow,
            LifecycleStatus = NotificationConstants.SentStatus,
            SentAt = UtcNow,
            NotificationRecipients = reviewerIds.Select(reviewerId =>
                new NotificationRecipient
                {
                    RecipientId = Guid.CreateVersion7(),
                    NotificationId = notificationId,
                    StaffId = reviewerId,
                    DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
                    IsHidden = false
                }).ToList()
        };
        await _notificationRepository.AddAsync(notification, cancellationToken);
        await _notificationRepository.SaveChangesAsync(cancellationToken);

        var response = notification.ToQueuedResponse();
        foreach (var reviewerId in reviewerIds)
        {
            try
            {
                await _realtimePublisher.PublishToStaffAsync(
                    reviewerId,
                    response,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Notification {NotificationId} could not be delivered to staff member {RecipientId}.",
                    notificationId,
                    reviewerId);
            }
        }
    }

    private static string FormatSignedPoints(int value) => value > 0 ? $"+{value}" : value.ToString();

    private static string NormalizeNotificationReason(string value)
    {
        var normalized = value.Trim();
        const int maximumLength = 500;
        return normalized.Length <= maximumLength
            ? normalized
            : normalized[..maximumLength].TrimEnd() + "...";
    }

    private static string FormatDuration(int minutes)
    {
        if (minutes % 1440 == 0) return $"{minutes / 1440} day(s)";
        if (minutes % 60 == 0) return $"{minutes / 60} hour(s)";
        return $"{minutes} minute(s)";
    }

    private string? ResolveCanonicalAddress(Notification notification) =>
        notification.RecipientScope == NotificationConstants.ByLocationScope
            ? _addresses?.Resolve(notification.ProvinceCode, notification.CommuneCode)?.CanonicalAddress
            : null;

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    private static (int Page, int PageSize) NormalizePage(int page, int pageSize)
    {
        if (page < 1) throw new RequestValidationException("Page must be greater than zero.");
        if (pageSize is < 1 or > 50)
            throw new RequestValidationException("PageSize must be between 1 and 50.");
        return (page, pageSize);
    }

    private static string? NormalizeSearch(string? value)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized)) return null;
        if (normalized.Length > 200)
            throw new RequestValidationException("Search must not exceed 200 characters.");
        return normalized;
    }

    private static string? NormalizeOption(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(normalized) || normalized == "all" ? null : normalized;
    }

    private static string? NormalizeAllowedOption(
        string? value, IReadOnlyCollection<string> allowed, string error)
    {
        var normalized = NormalizeOption(value);
        if (normalized is not null && !allowed.Contains(normalized, StringComparer.Ordinal))
            throw new RequestValidationException(error);
        return normalized;
    }

    private static void ValidateDateRange(DateTime? fromDate, DateTime? toDate)
    {
        if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            throw new RequestValidationException("FromDate must not be later than ToDate.");
    }

    private static NotificationPageResponse<T> ToPage<T>(
        IReadOnlyList<T> items, int totalCount, int page, int pageSize) => new()
    {
        Items = items,
        Page = page,
        PageSize = pageSize,
        TotalCount = totalCount,
        TotalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize)
    };

    private static bool ValidateActor(Guid actorId, string loginType)
    {
        if (actorId == Guid.Empty) throw new ArgumentException(null, nameof(actorId));
        return loginType switch
        {
            AuthConstants.UserLoginType => false,
            AuthConstants.StaffLoginType => true,
            _ => throw new ArgumentException(null, nameof(loginType))
        };
    }

    private static int? CalculateAge(DateOnly? dateOfBirth, DateOnly today)
    {
        if (dateOfBirth is null) return null;
        var age = today.Year - dateOfBirth.Value.Year;
        if (dateOfBirth.Value > today.AddYears(-age)) age--;
        return Math.Max(age, 0);
    }

    private sealed record ManagedNotificationInput(
        string NotificationType,
        string Title,
        string Content,
        string[] Audiences,
        string RecipientScope,
        string? ProvinceCode,
        string? CommuneCode,
        string? CanonicalAddress,
        DateTime? ScheduledAt);

}
