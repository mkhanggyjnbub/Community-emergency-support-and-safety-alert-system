using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using Microsoft.Extensions.Logging;

namespace SOS.BLL.Services.Implementations;

public sealed class RescueService(
    IRescueRepository rescues,
    ISosRequestRepository sosRequests,
    IUserRepository users,
    INotificationRepository notifications,
    ISosRequestService sosRequestService,
    TimeProvider timeProvider,
    ISosRealtimePublisher? realtime = null,
    INotificationService? lifecycleNotifications = null,
    ILogger<RescueService>? logger = null) : IRescueService
{
    private static readonly string[] ActiveStatuses =
        ["pending", "accepted", "en_route", "arrived"];

    public async Task<IReadOnlyList<AvailableRescueResponse>> GetAvailableAsync(
        Guid supporterUserId,
        CancellationToken cancellationToken = default)
    {
        await EnsureEligibleSupporterAsync(supporterUserId, cancellationToken);
        var visible = await GetDispatchedSosAsync(supporterUserId, cancellationToken);
        var (assignments, _) = await rescues.GetPageAsync(
            rescue => rescue.SupporterUserId == supporterUserId &&
                ActiveStatuses.Contains(rescue.Status),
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
                request.RequesterUserId,
                request.RequesterName,
                request.Latitude,
                request.Longitude,
                request.LocationAccuracyM,
                request.LocationCapturedAt,
                request.DangerLevel,
                request.Status,
                request.TriggeredAt,
                assignment?.RescueRequestId,
                assignment?.Status);
        }).ToArray();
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
                rescue.CancelReason);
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
        var visible = await GetDispatchedSosAsync(supporterUserId, cancellationToken);
        if (visible.All(request => request.SosRequestId != sosRequestId))
            throw new ForbiddenException("This SOS request is not available to this Supporter.");

        var existing = await FindActiveAssignmentAsync(
            supporterUserId,
            sosRequestId,
            cancellationToken);
        if (existing is not null) return ToResponse(existing);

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
            var concurrent = await FindActiveAssignmentAsync(
                supporterUserId,
                sosRequestId,
                cancellationToken);
            return concurrent is null
                ? throw new ConflictException("This SOS response could not be recorded.")
                : ToResponse(concurrent);
        }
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
                recipient.Notification.NotificationType == NotificationConstants.SosAlertType &&
                recipient.Notification.TargetType == NotificationConstants.SosRequestTarget &&
                recipient.Notification.TargetId.HasValue)
            .Select(recipient => recipient.Notification.TargetId!.Value)
            .ToHashSet();
        if (dispatchedSosIds.Count == 0) return [];

        var visible = await sosRequestService.GetActiveForMapAsync(
            supporterUserId,
            AuthConstants.UserLoginType,
            "Supporter",
            cancellationToken);
        return visible
            .Where(request => dispatchedSosIds.Contains(request.SosRequestId))
            .ToArray();
    }

    private Task<RescueRequest?> FindActiveAssignmentAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken) => rescues.FirstOrDefaultAsync(
        rescue => rescue.SupporterUserId == supporterUserId &&
            rescue.SosRequestId == sosRequestId &&
            ActiveStatuses.Contains(rescue.Status),
        cancellationToken);

    private static AcceptRescueResponse ToResponse(RescueRequest rescue) => new(
        rescue.RescueRequestId,
        rescue.SosRequestId,
        rescue.Status,
        ToDateTimeOffset(rescue.RespondedAt ?? rescue.AssignedAt));

    private static DateTimeOffset ToDateTimeOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? ToNullableDateTimeOffset(DateTime? value) =>
        value.HasValue ? ToDateTimeOffset(value.Value) : null;
}
