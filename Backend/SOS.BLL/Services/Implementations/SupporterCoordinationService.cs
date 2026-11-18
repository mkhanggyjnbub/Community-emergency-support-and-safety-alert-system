using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Mappings;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.Policies.Credibility;
namespace SOS.BLL.Services.Implementations;
public sealed class SupporterCoordinationService(ISupporterCoordinationRepository repository, ISupporterSearchService search, IUserRepository users, IStaffRepository staff, IAuthUnitOfWork work, TimeProvider clock, INotificationRealtimePublisher realtime, ILogger<SupporterCoordinationService> logger, ICredibilitySupportRealtimePublisher? performanceRealtime = null, CredibilityAccessPolicy? credibilityPolicy = null) : ISupporterCoordinationService
{
    public async Task<SupporterList> ListAsync(string? text, string? status, bool? available, int page, int pageSize, CancellationToken ct)
    {
        text = text?.Trim().ToLowerInvariant() ?? "";
        status = string.IsNullOrWhiteSpace(status) ? null : status;
        if (text.Length > 200 || status is not (null or "pending" or "active" or "inactive" or "suspended") || page is < 1 or > 100000 || pageSize is < 1 or > 100) throw new RequestValidationException("Invalid Supporter filters or pagination.");
        var result = await repository.ListAsync(text, status, available, page, pageSize, ct);
        return new(result.Items.Select(u => SupporterSearchService.Summary(u, clock.GetUtcNow().UtcDateTime)).ToArray(), result.Total, page, pageSize);
    }
    public async Task<IReadOnlyList<CoordinationSos>> ActiveSosAsync(CancellationToken ct) => (await repository.ActiveSosAsync(ct)).Select(s => new CoordinationSos(s.SosRequestId, s.RequesterUser.FullName, (s.LastLocation ?? s.Location).Y, (s.LastLocation ?? s.Location).X, s.Status, s.TriggeredAt)).ToArray();
    public async Task<IReadOnlyList<NearbySupporter>> NearbyAsync(double latitude, double longitude, double radiusKm, Guid? sosRequestId, CancellationToken ct)
    {
        Guid? exclude = null;
        if (sosRequestId.HasValue) {
            var sos = await ActiveSos(sosRequestId.Value, ct);
            latitude = (sos.LastLocation ?? sos.Location).Y; longitude = (sos.LastLocation ?? sos.Location).X; exclude = sos.RequesterUserId;
        }
        return await search.FindAsync(latitude, longitude, radiusKm, exclude, ct);
    }
    public async Task<IReadOnlyList<SupportAssignment>> AssignmentsAsync(Guid? sos, Guid? owner, CancellationToken ct) => (await repository.AssignmentsAsync(sos, owner, ct)).Select(Map).ToArray();
    public async Task<SupportAssignment> AssignAsync(Guid dispatcher, AssignSupporterRequest request, CancellationToken ct)
    {
        SupporterSearchService.Validate(0,0,request.RadiusKm);
        if (request.SosRequestId == Guid.Empty || request.SupporterId == Guid.Empty) throw new RequestValidationException("Select an SOS and a Supporter.");
        Notification? notification = null;
        try {
            var result = await work.ExecuteAsync($"coordination:supporter:{request.SupporterId:N}", async token => {
                var actor = await staff.FirstOrDefaultAsync(s => s.StaffId == dispatcher, token);
                if (actor?.Position != "Dispatcher" || actor.Status != "active") throw new ForbiddenException("Only an active Dispatcher can assign Supporters.");
                await repository.LockSupporterAsync(request.SupporterId, token);
                await repository.LockSosAsync(request.SosRequestId, token);
                var sos = await ActiveSos(request.SosRequestId, token);
                var user = await users.FirstOrDefaultAsync(u => u.AppUserId == request.SupporterId, token) ?? throw new KeyNotFoundException("Supporter not found.");
                var existing = await repository.ExistingAsync(request.SosRequestId, request.SupporterId, token);
                if (existing != null) { existing.SosRequest = sos; existing.SupporterUser = user; return Map(existing); }
                EnsureCredibility(user);
                EnsureAvailable(user);
                var now = clock.GetUtcNow().UtcDateTime;
                if (user.AppUserId == sos.RequesterUserId || user.SupportLocation == null || user.SupportLocationCapturedAt == null || user.SupportLocationCapturedAt < now.AddMinutes(-6)) throw new ConflictException("The Supporter no longer has an eligible recent location. Refresh candidates.");
                var location = sos.LastLocation ?? sos.Location;
                if (SupporterSearchService.DistanceKm(location.Y,location.X,user.SupportLocation.Y,user.SupportLocation.X) > request.RadiusKm || await repository.BusyAsync(user.AppUserId,null,token)) throw new ConflictException("The Supporter is outside the selected radius or is busy. Refresh candidates.");
                var row = new RescueRequest { RescueRequestId = Guid.CreateVersion7(), SosRequestId = sos.SosRequestId, SupporterUserId = user.AppUserId, DispatcherStaffId = dispatcher, Status = "pending", AssignedAt = now, SosRequest = sos, SupporterUser = user };
                notification = repository.Add(row);
                if (notification != null) notification.CreatedByStaff = actor;
                return Map(row);
            }, ct);
            // The assignment is already committed. Live-delivery failure must not invite a duplicate submit.
            if (notification != null) {
                try { await realtime.PublishToUserAsync(request.SupporterId, notification.ToQueuedResponse(), ct); }
                catch (Exception) { logger.LogWarning("Support assignment {AssignmentId} was saved but its live notification could not be delivered.", result.AssignmentId); }
            }
            await PublishPerformanceChangedAsync(
                request.SupporterId,
                result.AssignmentId,
                "assignment_created",
                ct);
            return result;
        } catch (PersistenceConflictException) { throw new ConflictException("An active assignment already exists. Refresh assignments."); }
    }
    public async Task<SupportAssignment> RespondAsync(Guid owner, Guid assignment, bool accept, CancellationToken ct)
    {
        var result = await work.ExecuteAsync($"coordination:supporter:{owner:N}", async token => {
            var row = await repository.FindAsync(assignment, token);
            if (row == null || row.SupporterUserId != owner || row.DispatcherStaffId == null) throw new KeyNotFoundException("Assignment not found.");
            var desired = accept ? "accepted" : "declined";
            if (row.Status == desired) return Map(row);
            if (accept)
                await repository.LockSupporterAsync(owner, token);
            await repository.LockSosAsync(row.SosRequestId, token);
            if (row.Status != "pending") throw new ConflictException("This request has already been answered. Refresh requests.");
            if (row.SosRequest.Status is not ("pending" or "active")) throw new ConflictException("This SOS is no longer active.");
            if (accept) {
                var supporter = await users.FirstOrDefaultAsync(u => u.AppUserId == owner, token)
                    ?? throw new KeyNotFoundException("Supporter not found.");
                EnsureCredibility(supporter);
                EnsureAvailable(supporter);
                if (owner == row.SosRequest.RequesterUserId || await repository.BusyAsync(owner, row.SosRequestId, token)) throw new ConflictException("You are already supporting another active SOS.");
                if (row.SosRequest.Status == "pending") row.SosRequest.Status = "active";
            }
            row.Status = desired; row.RespondedAt = clock.GetUtcNow().UtcDateTime;
            return Map(row);
        }, ct);
        await PublishPerformanceChangedAsync(
            owner,
            assignment,
            accept ? "assignment_accepted" : "assignment_declined",
            ct);
        return result;
    }

    private void EnsureCredibility(AppUser user) => credibilityPolicy?.EnsureAllowed(
        CredibilityFeatureCodes.SupporterAcceptRescue,
        user.CredibilityScore,
        user.SuspensionIsPermanent || user.SuspendedUntil > clock.GetUtcNow().UtcDateTime ||
            string.Equals(user.Status, "suspended", StringComparison.OrdinalIgnoreCase),
        string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase));

    private Task PublishPerformanceChangedAsync(
        Guid supporterUserId,
        Guid assignmentId,
        string changeType,
        CancellationToken cancellationToken) => performanceRealtime is null
        ? Task.CompletedTask
        : RealtimePublishHelper.TryPublishAsync(
            () => performanceRealtime.PublishSupporterPerformanceChangedAsync(
                new AccountMetricChangedDto(
                    Guid.NewGuid(),
                    supporterUserId,
                    changeType,
                    assignmentId,
                    clock.GetUtcNow().UtcDateTime),
                cancellationToken),
            logger,
            CredibilityRealtimeConstants.SupporterPerformanceChangedEvent,
            assignmentId,
            cancellationToken);
    private async Task<SosRequest> ActiveSos(Guid id, CancellationToken ct) {
        var sos = await repository.SosAsync(id, ct) ?? throw new KeyNotFoundException("SOS request not found.");
        if (sos.Status is not ("pending" or "active")) throw new ConflictException("This SOS is no longer active.");
        return sos;
    }
    private static void EnsureAvailable(AppUser u) {
        if (u.UserType != "Supporter" || u.Status != "active" || u.SupporterStatus != "active" || !u.IsAvailableForSupport) throw new ConflictException("An active, available Supporter is required.");
    }
    private static SupportAssignment Map(RescueRequest a) => new(a.RescueRequestId,a.SosRequestId,a.SupporterUserId,a.SupporterUser.FullName,a.SosRequest.RequesterUser.FullName,a.Status,a.AssignedAt,a.RespondedAt,(a.SosRequest.LastLocation ?? a.SosRequest.Location).Y,(a.SosRequest.LastLocation ?? a.SosRequest.Location).X);
}
