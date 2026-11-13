using Microsoft.Extensions.Logging;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class SosDispatchService(
    INotificationRepository notifications,
    IGenericRepository<NotificationRecipient> recipients,
    IUserRepository users,
    IStaffRepository staff,
    ISafetyCircleRepository safetyCircles,
    IRescueRepository rescues,
    INotificationRealtimePublisher realtime,
    TimeProvider timeProvider,
    ILogger<SosDispatchService> logger) : ISosDispatchService
{
    private static readonly double[] RadiusStepsKm = [1, 3, 5, 10];
    private static readonly string[] ActiveAcceptedStatuses = ["accepted", "en_route", "arrived"];

    public async Task DispatchAsync(
        SosRequest request,
        bool notifySupportersAndDispatchers,
        bool notifySafetyCircle,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!notifySupportersAndDispatchers && !notifySafetyCircle) return;
        if (await rescues.ExistsAsync(rescue =>
                rescue.SosRequestId == request.SosRequestId &&
                ActiveAcceptedStatuses.Contains(rescue.Status), cancellationToken))
            return;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var supporterIds = notifySupportersAndDispatchers
            ? await FindSupportersForCurrentStepAsync(request, now, cancellationToken)
            : [];
        var notificationExists = await notifications.ExistsAsync(
            notification => notification.NotificationId == request.SosRequestId,
            cancellationToken);
        var existing = notificationExists
            ? await GetExistingRecipientsAsync(request.SosRequestId, cancellationToken)
            : new HashSet<(Guid? UserId, Guid? StaffId)>();

        var newUserIds = new HashSet<Guid>(supporterIds);
        var newStaffIds = new HashSet<Guid>();
        if (notifySupportersAndDispatchers &&
            now - request.TriggeredAt >= TimeSpan.FromSeconds(60))
        {
            var dispatchers = await staff.GetStaffsAsync(
                "Dispatcher", "active", null, cancellationToken);
            newStaffIds.UnionWith(dispatchers.Select(dispatcher => dispatcher.StaffId));
        }
        if (!notificationExists && notifySafetyCircle)
            await AddSafetyCircleAudienceAsync(request.RequesterUserId, newUserIds, cancellationToken);

        newUserIds.Remove(request.RequesterUserId);
        newUserIds.RemoveWhere(id => existing.Contains((id, null)));
        newStaffIds.RemoveWhere(id => existing.Contains((null, id)));
        if (newUserIds.Count == 0 && newStaffIds.Count == 0) return;

        var notification = notificationExists
            ? await notifications.GetByIdAsync([request.SosRequestId], cancellationToken)
                ?? throw new InvalidOperationException("SOS notification disappeared during dispatch.")
            : CreateNotification(request, now);
        var additions = newUserIds.Select(id => NewUserRecipient(request.SosRequestId, id))
            .Concat(newStaffIds.Select(id => NewStaffRecipient(request.SosRequestId, id)))
            .ToList();

        try
        {
            if (notificationExists)
            {
                await recipients.AddRangeAsync(additions, cancellationToken);
                await recipients.SaveChangesAsync(cancellationToken);
            }
            else
            {
                notification.NotificationRecipients = additions;
                await notifications.AddAsync(notification, cancellationToken);
                await notifications.SaveChangesAsync(cancellationToken);
            }
        }
        catch (PersistenceConflictException)
        {
            // Another API instance dispatched the same radius step first.
            return;
        }

        var response = notification.ToQueuedResponse();
        foreach (var id in newUserIds)
        {
            try { await realtime.PublishToUserAsync(id, response, cancellationToken); }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "SOS notification {NotificationId} could not be delivered to {RecipientId}.", request.SosRequestId, id);
            }
        }
        foreach (var id in newStaffIds)
        {
            try { await realtime.PublishToStaffAsync(id, response, cancellationToken); }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "SOS notification {NotificationId} could not be delivered to staff {RecipientId}.", request.SosRequestId, id);
            }
        }
    }

    public async Task<AdditionalSupportDispatchResult> RequestAdditionalSupportAsync(
        SosRequest request,
        Guid rescueRequestId,
        Guid requestingSupporterId,
        bool notifySupporters,
        bool notifyDispatchers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (rescueRequestId == Guid.Empty)
            throw new ArgumentException(null, nameof(rescueRequestId));
        if (requestingSupporterId == Guid.Empty)
            throw new ArgumentException(null, nameof(requestingSupporterId));
        if (!notifySupporters && !notifyDispatchers)
            throw new ArgumentException("At least one additional support audience is required.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var cooldownStartedAt = now.AddMinutes(-2);
        if (await notifications.ExistsAsync(notification =>
                notification.NotificationType == NotificationConstants.AdditionalRescueSupportType &&
                notification.TargetId == request.SosRequestId &&
                notification.CreatedByAppUserId == requestingSupporterId &&
                notification.CreatedAt >= cooldownStartedAt,
                cancellationToken))
            throw new ConflictException(
                "Wait two minutes before requesting additional rescue support again.");

        var assignments = await rescues.GetActiveBySosAsync(
            request.SosRequestId,
            cancellationToken);
        var assignedSupporterIds = assignments
            .Select(item => item.SupporterUserId)
            .ToHashSet();
        var supporterIds = notifySupporters
            ? await FindAdditionalSupportersAsync(request, now, cancellationToken)
            : [];
        supporterIds.Remove(request.RequesterUserId);
        supporterIds.Remove(requestingSupporterId);
        supporterIds.ExceptWith(assignedSupporterIds);

        var dispatcherIds = new HashSet<Guid>();
        if (notifyDispatchers)
        {
            var dispatchers = await staff.GetStaffsAsync(
                "Dispatcher",
                "active",
                null,
                cancellationToken);
            dispatcherIds.UnionWith(dispatchers.Select(item => item.StaffId));
        }

        var notificationId = Guid.CreateVersion7();
        var notification = CreateAdditionalSupportNotification(
            notificationId,
            request,
            requestingSupporterId,
            notifySupporters,
            notifyDispatchers,
            now);
        notification.NotificationRecipients = supporterIds
            .Select(id => NewUserRecipient(notificationId, id))
            .Concat(dispatcherIds.Select(id => NewStaffRecipient(notificationId, id)))
            .ToList();
        await notifications.AddAsync(notification, cancellationToken);
        await notifications.SaveChangesAsync(cancellationToken);

        var response = notification.ToQueuedResponse();
        foreach (var id in supporterIds)
        {
            try { await realtime.PublishToUserAsync(id, response, cancellationToken); }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Additional rescue notification {NotificationId} could not be delivered to {RecipientId}.",
                    notificationId,
                    id);
            }
        }
        foreach (var id in dispatcherIds)
        {
            try { await realtime.PublishToStaffAsync(id, response, cancellationToken); }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Additional rescue notification {NotificationId} could not be delivered to staff {RecipientId}.",
                    notificationId,
                    id);
            }
        }

        return new AdditionalSupportDispatchResult(
            notificationId,
            supporterIds.Count,
            dispatcherIds.Count,
            new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc)));
    }

    private async Task<HashSet<Guid>> FindSupportersForCurrentStepAsync(
        SosRequest request, DateTime now, CancellationToken cancellationToken)
    {
        var supporters = await users.GetUsersAsync("Supporter", "active", null, null, cancellationToken);
        var candidates = supporters.Where(supporter =>
                supporter.IsAvailableForSupport &&
                string.Equals(supporter.SupporterStatus, "active", StringComparison.OrdinalIgnoreCase) &&
                supporter.SupportLocation is not null &&
                supporter.SupportLocationCapturedAt >= now.AddMinutes(-6))
            .Select(supporter => new
            {
                supporter.AppUserId,
                DistanceKm = DistanceKm(request.LastLocation ?? request.Location, supporter.SupportLocation!)
            })
            .OrderBy(candidate => candidate.DistanceKm)
            .ToList();
        var busySupporterIds = await rescues.GetBusySupporterIdsAsync(
            candidates.Select(candidate => candidate.AppUserId).ToArray(),
            cancellationToken);
        candidates.RemoveAll(candidate => busySupporterIds.Contains(candidate.AppUserId));

        var radius = ResolveRadiusKm(
            now - request.TriggeredAt,
            candidates.Select(candidate => candidate.DistanceKm).ToArray());
        return candidates.Where(candidate => candidate.DistanceKm <= radius)
            .Select(candidate => candidate.AppUserId)
            .ToHashSet();
    }

    private async Task<HashSet<Guid>> FindAdditionalSupportersAsync(
        SosRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var supporters = await users.GetUsersAsync(
            "Supporter",
            "active",
            null,
            null,
            cancellationToken);
        var requestLocation = request.LastLocation ?? request.Location;
        var candidates = supporters
            .Where(supporter =>
                supporter.IsAvailableForSupport &&
                string.Equals(
                    supporter.SupporterStatus,
                    "active",
                    StringComparison.OrdinalIgnoreCase) &&
                supporter.SupportLocation is not null &&
                supporter.SupportLocationCapturedAt >= now.AddMinutes(-6) &&
                DistanceKm(requestLocation, supporter.SupportLocation) <= RadiusStepsKm[^1])
            .Select(supporter => supporter.AppUserId)
            .ToHashSet();
        var busySupporterIds = await rescues.GetBusySupporterIdsAsync(
            candidates.ToArray(),
            cancellationToken);
        candidates.ExceptWith(busySupporterIds);
        return candidates;
    }

    private async Task<HashSet<(Guid? UserId, Guid? StaffId)>> GetExistingRecipientsAsync(
        Guid notificationId, CancellationToken cancellationToken)
    {
        const int pageSize = 100;
        var result = new HashSet<(Guid?, Guid?)>();
        var page = 1;
        int total;
        do
        {
            var batch = await recipients.GetPageAsync(
                recipient => recipient.NotificationId == notificationId,
                recipient => recipient.RecipientId, page, pageSize, cancellationToken);
            total = batch.TotalCount;
            result.UnionWith(batch.Items.Select(item => (item.AppUserId, item.StaffId)));
            page++;
        } while (result.Count < total);
        return result;
    }

    private async Task AddSafetyCircleAudienceAsync(
        Guid requesterId, HashSet<Guid> audience, CancellationToken cancellationToken)
    {
        var owned = await safetyCircles.GetOverviewByOwnerAsync(requesterId, cancellationToken);
        if (owned is not null)
            audience.UnionWith(owned.SafetyCircleMembers.Where(member => member.Status == "accepted").Select(member => member.MemberUserId));
        var memberships = await safetyCircles.GetMembershipsByUserAsync(requesterId, cancellationToken);
        foreach (var membership in memberships.Where(member => member.Status == "accepted"))
        {
            audience.Add(membership.Circle.OwnerUserId);
            audience.UnionWith(membership.Circle.SafetyCircleMembers
                .Where(member => member.Status == "accepted")
                .Select(member => member.MemberUserId));
        }
    }

    private static Notification CreateNotification(SosRequest request, DateTime createdAt)
    {
        return new Notification
        {
            NotificationId = request.SosRequestId,
            CreatedByAppUserId = request.RequesterUserId,
            NotificationType = NotificationConstants.SosAlertType,
            Title = "Nearby SOS request",
            Content = $"A community member needs support. Danger level: {request.DangerLevel}.",
            TargetType = NotificationConstants.SosRequestTarget,
            TargetId = request.SosRequestId,
            CreatedAt = createdAt
        };
    }

    private static Notification CreateAdditionalSupportNotification(
        Guid notificationId,
        SosRequest request,
        Guid requestingSupporterId,
        bool notifySupporters,
        bool notifyDispatchers,
        DateTime createdAt) => new()
    {
        NotificationId = notificationId,
        CreatedByAppUserId = requestingSupporterId,
        NotificationType = NotificationConstants.AdditionalRescueSupportType,
        Title = "Additional rescue support requested",
        Content = $"An active rescue needs more support. Danger level: {request.DangerLevel}.",
        TargetType = NotificationConstants.SosRequestTarget,
        TargetId = request.SosRequestId,
        CreatedAt = createdAt,
        ExpiresAt = createdAt.AddMinutes(15),
        TargetAudiences = notifySupporters && notifyDispatchers
            ? ["supporter", "dispatcher"]
            : notifySupporters ? ["supporter"] : ["dispatcher"],
        RecipientScope = "rescue",
        LifecycleStatus = NotificationConstants.SentStatus
    };

    private static NotificationRecipient NewUserRecipient(Guid notificationId, Guid userId) => new()
    {
        RecipientId = Guid.CreateVersion7(), NotificationId = notificationId, AppUserId = userId,
        DeliveryStatus = NotificationConstants.PendingDeliveryStatus, IsHidden = false
    };

    private static NotificationRecipient NewStaffRecipient(Guid notificationId, Guid staffId) => new()
    {
        RecipientId = Guid.CreateVersion7(), NotificationId = notificationId, StaffId = staffId,
        DeliveryStatus = NotificationConstants.PendingDeliveryStatus, IsHidden = false
    };

    private static double DistanceKm(NetTopologySuite.Geometries.Point from, NetTopologySuite.Geometries.Point to)
    {
        const double earthRadiusKm = 6371.0088;
        var latitude1 = DegreesToRadians(from.Y);
        var latitude2 = DegreesToRadians(to.Y);
        var latitudeDelta = latitude2 - latitude1;
        var longitudeDelta = DegreesToRadians(to.X - from.X);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) +
                Math.Cos(latitude1) * Math.Cos(latitude2) * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    internal static double ResolveRadiusKm(
        TimeSpan elapsed,
        IReadOnlyCollection<double> candidateDistancesKm)
    {
        var step = elapsed < TimeSpan.FromSeconds(15) ? 0
            : elapsed < TimeSpan.FromSeconds(30) ? 1
            : elapsed < TimeSpan.FromSeconds(60) ? 2 : 3;
        while (step < RadiusStepsKm.Length - 1 &&
               candidateDistancesKm.All(distance => distance > RadiusStepsKm[step]))
            step++;
        return RadiusStepsKm[step];
    }
}
