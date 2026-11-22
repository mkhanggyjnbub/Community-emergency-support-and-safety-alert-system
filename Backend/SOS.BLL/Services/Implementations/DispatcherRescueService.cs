using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class DispatcherRescueService(
    ISosRequestRepository sosRequests,
    IUserRepository users,
    IRescueRepository rescues,
    INotificationRepository notifications,
    IGenericRepository<NotificationRecipient> recipients,
    ISupporterPresenceService supporterPresence,
    INotificationRealtimePublisher realtime,
    TimeProvider timeProvider,
    ILogger<DispatcherRescueService> logger, IGenericRepository<AdditionalRescueRequest>? additionalRequests = null, IAuthUnitOfWork? work = null) : IDispatcherRescueService
{
    public async Task<IReadOnlyList<AdditionalRescueRequestResponse>> GetAdditionalRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await sosRequests.GetAdditionalRescueRequestsAsync(100, cancellationToken);

        return items.Select(item => new AdditionalRescueRequestResponse(
                item.AdditionalRescueRequestId,
                item.SosRequestId,
                item.RequestingRescueRequestId,
                item.RequestingSupporterUserId,
                item.RequestingSupporterUser.FullName,
                item.Reason,
                item.RequestedSupporterCount,
                item.AcceptedSupporterCount,
                item.Status,
                item.SosRequest.Status,
                item.SosRequest.DangerLevel,
                ToOffset(item.CreatedAt)!.Value,
                ToOffset(item.ExpiresAt)!.Value,
                ToOffset(item.FulfilledAt)))
            .ToArray();
    }

    public async Task<IReadOnlyList<DispatcherSupporterCandidateResponse>> GetSupportersAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken = default)
    {
        var request = await GetActiveRequestAsync(sosRequestId, cancellationToken);
        var supporters = await users.GetUsersAsync(
            "Supporter", null, null, null, cancellationToken);
        var supporterIds = supporters.Select(item => item.AppUserId).ToArray();
        var presenceStatuses = await supporterPresence.GetStatusesAsync(
            supporterIds, cancellationToken);
        var busyIds = await rescues.GetBusySupporterIdsAsync(
            supporterIds, cancellationToken);
        var assignedIds = (await rescues.GetActiveBySosAsync(
                sosRequestId, cancellationToken))
            .Select(item => item.SupporterUserId)
            .ToHashSet();
        var invitationId = (await OpenReinforcementAsync(sosRequestId, cancellationToken))?.AdditionalRescueRequestId ?? sosRequestId;
        var invitedIds = (await notifications.GetAppUserRecipientIdsAsync(
                invitationId, cancellationToken))
            .ToHashSet();
        var requestLocation = request.LastLocation ?? request.Location;

        return supporters
            .Select(supporter => ToCandidate(
                supporter,
                requestLocation,
                presenceStatuses.TryGetValue(supporter.AppUserId, out var presence) && presence.IsOnline,
                presence?.LastSeenAt,
                busyIds.Contains(supporter.AppUserId),
                assignedIds.Contains(supporter.AppUserId),
                invitedIds.Contains(supporter.AppUserId)))
            .OrderByDescending(item => item.CanInvite)
            .ThenByDescending(item => item.IsReadyToHelp)
            .ThenBy(item => item.DistanceKm ?? double.MaxValue)
            .ThenBy(item => item.FullName)
            .ToArray();
    }

    public async Task<InviteSupporterResponse> InviteSupporterAsync(Guid dispatcherStaffId, Guid sosRequestId,
        Guid supporterUserId, CancellationToken cancellationToken = default)
    {
        Notification? queued = null;
        var result = work is null
            ? await InviteCoreAsync(dispatcherStaffId, sosRequestId, supporterUserId, cancellationToken, n => queued = n)
            : await work.ExecuteAsync($"dispatcher:invitations:{sosRequestId:N}",
                ct => InviteCoreAsync(dispatcherStaffId, sosRequestId, supporterUserId, ct, n => queued = n), cancellationToken);
        if (queued is not null) {
            try { await realtime.PublishToUserAsync(supporterUserId, queued.ToQueuedResponse(), cancellationToken); }
            catch (Exception exception) { logger.LogWarning(exception, "Invitation for SOS {SosRequestId} was saved but realtime delivery failed.", sosRequestId); }
        }
        return result;
    }
    private async Task<InviteSupporterResponse> InviteCoreAsync(
        Guid dispatcherStaffId,
        Guid sosRequestId,
        Guid supporterUserId,
        CancellationToken cancellationToken, Action<Notification> onQueued)
    {
        if (dispatcherStaffId == Guid.Empty)
            throw new ArgumentException("A Dispatcher account is required.", nameof(dispatcherStaffId));
        if (supporterUserId == Guid.Empty)
            throw new ArgumentException("A Supporter account is required.", nameof(supporterUserId));

        var request = await GetActiveRequestAsync(sosRequestId, cancellationToken);
        var supporter = await users.GetByIdAsync([supporterUserId], cancellationToken)
            ?? throw new KeyNotFoundException("Supporter account not found.");
        if (!string.Equals(supporter.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Supporter account not found.");
        if (!IsActiveSupporter(supporter) || !supporter.IsAvailableForSupport)
            throw new ForbiddenException("This Supporter is not Ready to help.");

        var assigned = await rescues.GetActiveBySosAsync(sosRequestId, cancellationToken);
        if (assigned.Any(item => item.SupporterUserId == supporterUserId))
            throw new ConflictException("This Supporter is already assigned to the SOS request.");
        var busyIds = await rescues.GetBusySupporterIdsAsync(
            [supporterUserId], cancellationToken);
        if (busyIds.Contains(supporterUserId))
            throw new ConflictException("This Supporter is currently helping another SOS request.");
        var presence = await supporterPresence.GetStatusesAsync(
            [supporterUserId], cancellationToken);
        if (!presence.TryGetValue(supporterUserId, out var supporterPresenceStatus) ||
            !supporterPresenceStatus.IsOnline)
            throw new ConflictException("This Supporter is currently offline.");

        var reinforcement = await OpenReinforcementAsync(sosRequestId, cancellationToken);
        if (reinforcement is null && assigned.Any(item => item.AdditionalRescueRequestId == null))
            throw new ConflictException("This SOS already has a primary Supporter. Request reinforcement before inviting more Supporters.");
        var invitationId = reinforcement?.AdditionalRescueRequestId ?? sosRequestId;
        var now = timeProvider.GetUtcNow();
        var existingRecipientIds = await notifications.GetAppUserRecipientIdsAsync(
            invitationId, cancellationToken);
        if (existingRecipientIds.Contains(supporterUserId))
            return new InviteSupporterResponse(sosRequestId, supporterUserId, true, now);

        var notification = await notifications.GetByIdAsync(
            [invitationId], cancellationToken);
        var recipient = new NotificationRecipient
        {
            RecipientId = Guid.CreateVersion7(),
            NotificationId = invitationId,
            AppUserId = supporterUserId,
            DeliveryStatus = NotificationConstants.PendingDeliveryStatus,
            IsHidden = false
        };

        try
        {
            if (notification is null)
            {
                notification = CreateNotification(
                    request, dispatcherStaffId, now.UtcDateTime);
                if (reinforcement is not null) {
                    notification.NotificationId = invitationId;
                    notification.NotificationType = NotificationConstants.AdditionalRescueSupportType;
                    notification.Title = "Dispatcher invited you to reinforce an SOS";
                    notification.Content = reinforcement.Reason;
                    notification.ExpiresAt = reinforcement.ExpiresAt;
                }
                notification.NotificationRecipients = [recipient];
                await notifications.AddAsync(notification, cancellationToken);
                await notifications.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await recipients.AddAsync(recipient, cancellationToken);
                await recipients.SaveChangesAsync(cancellationToken);
            }
        }
        catch (PersistenceConflictException)
        {
            return new InviteSupporterResponse(sosRequestId, supporterUserId, true, now);
        }

        onQueued(notification);

        return new InviteSupporterResponse(sosRequestId, supporterUserId, false, now);
    }

    private Task<AdditionalRescueRequest?> OpenReinforcementAsync(Guid sosId, CancellationToken ct) =>
        additionalRequests is null ? Task.FromResult<AdditionalRescueRequest?>(null) : additionalRequests.FirstOrDefaultAsync(
            r => r.SosRequestId == sosId && r.Status == "active" && r.ExpiresAt > timeProvider.GetUtcNow().UtcDateTime
                && r.AcceptedSupporterCount < r.RequestedSupporterCount, ct);
    private async Task<SosRequest> GetActiveRequestAsync(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException("An SOS request is required.", nameof(sosRequestId));
        var request = await sosRequests.GetByRequestIdAsync(
            sosRequestId, cancellationToken)
            ?? throw new KeyNotFoundException("SOS request not found.");
        if (request.Status is not ("pending" or "active"))
            throw new ConflictException("Supporters can only be invited to an active SOS request.");
        return request;
    }

    private static DispatcherSupporterCandidateResponse ToCandidate(
        AppUser supporter,
        NetTopologySuite.Geometries.Point requestLocation,
        bool isOnline,
        DateTimeOffset? lastSeenAt,
        bool isBusy,
        bool isAssigned,
        bool isInvited)
    {
        var active = IsActiveSupporter(supporter);
        var canInvite = active && supporter.IsAvailableForSupport && isOnline &&
            !isBusy && !isAssigned && !isInvited;
        var reason = isAssigned ? "Already assigned to this SOS"
            : isInvited ? "Invitation already sent"
            : isBusy ? "Currently helping another SOS"
            : !active ? "Supporter account is not active"
            : !supporter.IsAvailableForSupport ? "Not Ready to help"
            : !isOnline ? "Supporter is currently offline"
            : null;
        var distance = supporter.SupportLocation is null
            ? (double?)null
            : Math.Round(DistanceKm(requestLocation, supporter.SupportLocation), 2);

        return new DispatcherSupporterCandidateResponse(
            supporter.AppUserId,
            supporter.FullName,
            supporter.AvatarUrl,
            supporter.PhoneNumber,
            supporter.Address,
            supporter.ProvinceCode,
            supporter.CommuneCode,
            supporter.Status,
            supporter.SupporterStatus,
            supporter.IsAvailableForSupport,
            isOnline,
            lastSeenAt,
            isBusy,
            isAssigned,
            isInvited,
            canInvite,
            reason,
            supporter.SupportLocation?.Y,
            supporter.SupportLocation?.X,
            ToOffset(supporter.SupportLocationCapturedAt),
            distance);
    }

    private static bool IsActiveSupporter(AppUser supporter) =>
        string.Equals(supporter.Status, "active", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(supporter.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase);

    private static Notification CreateNotification(
        SosRequest request,
        Guid dispatcherStaffId,
        DateTime createdAt) => new()
    {
        NotificationId = request.SosRequestId,
        CreatedByStaffId = dispatcherStaffId,
        NotificationType = NotificationConstants.SosAlertType,
        Title = "Dispatcher invited you to an SOS request",
        Content = $"A community member needs support. Danger level: {request.DangerLevel}.",
        TargetType = NotificationConstants.SosRequestTarget,
        TargetId = request.SosRequestId,
        CreatedAt = createdAt,
        TargetAudiences = ["supporter"],
        RecipientScope = "rescue",
        LifecycleStatus = NotificationConstants.SentStatus
    };

    private static DateTimeOffset? ToOffset(DateTime? value) => value.HasValue
        ? new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Utc))
        : null;

    private static double DistanceKm(
        NetTopologySuite.Geometries.Point from,
        NetTopologySuite.Geometries.Point to)
    {
        const double earthRadiusKm = 6371.0088;
        var latitude1 = DegreesToRadians(from.Y);
        var latitude2 = DegreesToRadians(to.Y);
        var latitudeDelta = latitude2 - latitude1;
        var longitudeDelta = DegreesToRadians(to.X - from.X);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) +
                Math.Cos(latitude1) * Math.Cos(latitude2) *
                Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double DegreesToRadians(double degrees) =>
        degrees * Math.PI / 180;
}
