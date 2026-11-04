using SOS.BLL.DTOs.Rescue;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class RescueService(
    IRescueRepository rescues,
    ISosRequestRepository sosRequests,
    IUserRepository users,
    INotificationRepository notifications,
    ISosRequestService sosRequestService,
    TimeProvider timeProvider) : IRescueService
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

    public async Task<AcceptRescueResponse> AcceptAsync(
        Guid supporterUserId,
        Guid sosRequestId,
        CancellationToken cancellationToken = default)
    {
        if (sosRequestId == Guid.Empty)
            throw new ArgumentException("An SOS request is required.", nameof(sosRequestId));

        await EnsureEligibleSupporterAsync(supporterUserId, cancellationToken);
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

    private async Task EnsureEligibleSupporterAsync(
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
        new DateTimeOffset(DateTime.SpecifyKind(
            rescue.RespondedAt ?? rescue.AssignedAt,
            DateTimeKind.Utc)));
}
