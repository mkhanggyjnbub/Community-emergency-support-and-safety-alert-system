using Microsoft.Extensions.Configuration;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class DispatcherRescueService(
    ISosRequestRepository sosRequests,
    IUserRepository users,
    IRescueRepository rescues,
    ISupporterCoordinationService coordination,
    TimeProvider timeProvider,
    IGenericRepository<AdditionalRescueRequest>? additionalRequests = null, IConfiguration? configuration = null) : IDispatcherRescueService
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
        var busyIds = await rescues.GetBusySupporterIdsAsync(
            supporterIds, cancellationToken);
        var openAssignments = await rescues.GetActiveBySosAsync(sosRequestId, cancellationToken);
        var assignedIds = openAssignments
            .Select(item => item.SupporterUserId)
            .ToHashSet();
        var assignments = await coordination.AssignmentsAsync(sosRequestId, null, cancellationToken);
        var invitedIds = assignments.Where(item => item.Status == "pending").Select(item => item.SupporterId).ToHashSet();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var reinforcement = additionalRequests is null ? null : await additionalRequests.FirstOrDefaultAsync(r =>
            r.SosRequestId == sosRequestId && r.Status == "active" && r.ExpiresAt > now
                && r.AcceptedSupporterCount < r.RequestedSupporterCount, cancellationToken);
        var capacityReason = reinforcement is null
            ? (openAssignments.Any(r => r.AdditionalRescueRequestId == null) ? "Primary assignment already exists; request reinforcement first" : null)
            : null;
        // Respect the repository's page-size limit without dropping earlier responses.
        const int pageSize = 100;
        var answeredIds = new HashSet<Guid>();
        var page = 1;
        int total;
        do
        {
            var result = await rescues.GetPageAsync(r => r.SosRequestId == sosRequestId && (r.Status == "declined" || r.Status == "cancelled"),
                r => r.RescueRequestId, page, pageSize, cancellationToken);
            answeredIds.UnionWith(result.Items.Select(r => r.SupporterUserId));
            total = result.TotalCount;
        } while ((long)page++ * pageSize < total);
        var requestLocation = request.LastLocation ?? request.Location;

        return supporters
            .Select(supporter => ToCandidate(
                supporter,
                requestLocation, request.RequesterUserId, now, SupporterEligibility.Radius(configuration),
                answeredIds.Contains(supporter.AppUserId) ? "Already declined or cancelled this SOS" : capacityReason,
                busyIds.Contains(supporter.AppUserId),
                assignedIds.Contains(supporter.AppUserId),
                invitedIds.Contains(supporter.AppUserId)))
            .OrderByDescending(item => item.CanInvite)
            .ThenBy(item => item.DistanceKm ?? double.MaxValue)
            .ThenBy(item => item.FullName)
            .ToArray();
    }

    public async Task<InviteSupporterResponse> InviteSupporterAsync(Guid dispatcherStaffId, Guid sosRequestId,
        Guid supporterUserId, CancellationToken cancellationToken = default)
    {
        var previous = await coordination.AssignmentsAsync(sosRequestId, null, cancellationToken);
        var result = await coordination.AssignAsync(dispatcherStaffId,
            new AssignSupporterRequest(sosRequestId, supporterUserId, SupporterEligibility.Radius(configuration)), cancellationToken);
        return new InviteSupporterResponse(sosRequestId, supporterUserId, previous.Any(a => a.AssignmentId == result.AssignmentId),
            new DateTimeOffset(DateTime.SpecifyKind(result.AssignedAt, DateTimeKind.Utc)));
    }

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
        Guid requester, DateTime now, double radius, string? capacityReason,
        bool isBusy,
        bool isAssigned,
        bool isInvited)
    {
        var reason = isInvited ? "Invitation already sent"
            : isAssigned ? "Already assigned to this SOS"
            : isBusy ? "Currently helping another SOS"
            : SupporterEligibility.Unavailable(
                supporter, requester, requestLocation, now, radius,
                allowProbationRecovery: true) ?? capacityReason;
        var canInvite = reason is null;
        var validLocation = SupporterEligibility.ValidLocation(supporter.SupportLocation);
        var distance = validLocation && SupporterEligibility.ValidLocation(requestLocation)
            ? (double?)SupporterSearchService.DistanceKm(requestLocation.Y, requestLocation.X,
                supporter.SupportLocation!.Y, supporter.SupportLocation.X) : null;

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
            SupporterEligibility.Fresh(supporter, now),
            ToOffset(supporter.SupportLocationCapturedAt),
            isBusy,
            isAssigned,
            isInvited,
            canInvite,
            reason,
            validLocation ? supporter.SupportLocation!.Y : null,
            validLocation ? supporter.SupportLocation!.X : null,
            ToOffset(supporter.SupportLocationCapturedAt),
            distance,
            string.Equals(supporter.SupporterStatus, "probation", StringComparison.OrdinalIgnoreCase));
    }

    private static DateTimeOffset? ToOffset(DateTime? value) => value.HasValue
        ? new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Utc))
        : null;

}
