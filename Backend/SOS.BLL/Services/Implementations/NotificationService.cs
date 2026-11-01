using Microsoft.Extensions.Logging;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Notifications;

namespace SOS.BLL.Services.Implementations;

public sealed class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;
    private readonly ISafetyCircleRepository _safetyCircleRepository;
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly INotificationRealtimePublisher _realtimePublisher;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        INotificationRepository notificationRepository,
        ISafetyCircleRepository safetyCircleRepository,
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        INotificationRealtimePublisher realtimePublisher,
        ILogger<NotificationService> logger)
    {
        _notificationRepository = notificationRepository;
        _safetyCircleRepository = safetyCircleRepository;
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    public async Task<IReadOnlyList<NotificationResponse>> GetUserNotificationsAsync(
        Guid actorId, string loginType, CancellationToken cancellationToken = default)
    {
        var isStaff = ValidateActor(actorId, loginType);
        var recipients = await _notificationRepository.GetNotificationsByRecipientAsync(
            actorId, isStaff, cancellationToken);
        return recipients.Select(recipient => recipient.ToListResponse()).ToList();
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

        return recipient.ToDetailResponse(
            DateTime.UtcNow, safetyCircleRequest, safetyCircleRemoval);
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
            foreach (var supporter in supporters.Where(supporter =>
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
    }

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

}
