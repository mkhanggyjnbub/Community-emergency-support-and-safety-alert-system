using SOS.BLL.Policies.Credibility;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Mappings;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
namespace SOS.BLL.Services.Implementations;
public sealed class SupporterCoordinationService(ISupporterCoordinationRepository repository, ISupporterSearchService search, IUserRepository users, IStaffRepository staff, IAuthUnitOfWork work, TimeProvider clock, INotificationRealtimePublisher realtime, ILogger<SupporterCoordinationService> logger, ICredibilitySupportRealtimePublisher? performanceRealtime = null, IGenericRepository<AdditionalRescueRequest>? additionalRequests = null, IRescueRepository? rescues = null, IRescueService? rescueService = null, IConfiguration? configuration = null, ISosRealtimePublisher? sosRealtime = null, CredibilityAccessPolicy? credibilityPolicy = null, ICredibilityAccessService? credibilityAccess = null, INotificationRepository? notifications = null, INotificationPushSender? pushSender = null) : ISupporterCoordinationService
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
        SupporterSearchService.Validate(latitude, longitude, radiusKm);
        return await search.FindAsync(latitude, longitude, Math.Min(radiusKm, SupporterEligibility.Radius(configuration)), exclude, ct);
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
                await repository.ExpirePendingAsync(request.SupporterId, clock.GetUtcNow().UtcDateTime, token);
                var existing = await repository.ExistingAsync(request.SosRequestId, request.SupporterId, token);
                if (existing != null) {
                    if (existing.Status == "pending" && existing.AdditionalRescueRequestId != null
                        && (existing.AdditionalRescueRequest is null || existing.AdditionalRescueRequest.Status != "active"
                            || existing.AdditionalRescueRequest.ExpiresAt <= clock.GetUtcNow().UtcDateTime
                            || existing.AdditionalRescueRequest.AcceptedSupporterCount >= existing.AdditionalRescueRequest.RequestedSupporterCount))
                        throw new ConflictException("This reinforcement invitation expired or all places are filled.");
                    existing.SosRequest = sos; existing.SupporterUser = user; return Map(existing); }
                if (credibilityAccess is not null)
                    await credibilityAccess.EnsureAllowedAsync(
                        user.AppUserId, CredibilityFeatureCodes.RescueAccept, token);
                else
                    credibilityPolicy?.EnsureAllowed(CredibilityFeatureCodes.RescueAccept, user.CredibilityScore,
                        AccountSuspensionState.IsSuspended(user, clock.GetUtcNow().UtcDateTime),
                        AccountSuspensionState.IsActive(user, clock.GetUtcNow().UtcDateTime));
                var now = clock.GetUtcNow().UtcDateTime;
                var location = sos.LastLocation ?? sos.Location;
                var unavailable = SupporterEligibility.Unavailable(user, sos.RequesterUserId, location, now,
                    Math.Min(request.RadiusKm, SupporterEligibility.Radius(configuration)),
                    allowProbationRecovery: true);
                if (unavailable is not null) throw new ConflictException(unavailable + ". Refresh candidates.");
                if (await repository.BusyAsync(user.AppUserId, null, token)) throw new ConflictException("The Supporter is busy. Refresh candidates.");
                if (rescues is not null && await rescues.ExistsAsync(r => r.SosRequestId == sos.SosRequestId
                    && r.SupporterUserId == user.AppUserId && (r.Status == "declined" || r.Status == "cancelled"), token))
                    throw new ConflictException("This Supporter already declined or cancelled this SOS.");
                var reinforcement = additionalRequests is null ? null : await additionalRequests.FirstOrDefaultAsync(r =>
                    r.SosRequestId == sos.SosRequestId && r.Status == "active" && r.ExpiresAt > now
                    && r.AcceptedSupporterCount < r.RequestedSupporterCount, token);
                var open = rescues is null ? [] : await rescues.GetActiveBySosAsync(sos.SosRequestId, token);
                if (reinforcement is null && open.Any(r => r.AdditionalRescueRequestId == null))
                    throw new ConflictException("This SOS already has a primary assignment. Request reinforcement first.");
                var row = new RescueRequest { RescueRequestId = Guid.CreateVersion7(), SosRequestId = sos.SosRequestId,
                    SupporterUserId = user.AppUserId, DispatcherStaffId = dispatcher, Status = "pending", AssignedAt = now,
                    AdditionalRescueRequestId = reinforcement?.AdditionalRescueRequestId, SosRequest = sos, SupporterUser = user };
                notification = repository.Add(row);
                if (notification != null) notification.CreatedByStaff = actor;
                return Map(row);
            }, ct);
            // The assignment is already committed. Live-delivery failure must not invite a duplicate submit.
            if (notification != null) {
                try { await realtime.PublishToUserAsync(request.SupporterId, notification.ToQueuedResponse(), ct); }
                catch (Exception) { logger.LogWarning("Support assignment {AssignmentId} was saved but its live notification could not be delivered.", result.AssignmentId); }
                if (notifications is not null && pushSender is not null) {
                    try {
                        var tokens = await notifications.GetActivePushTokensAsync([request.SupporterId], ct);
                        if (tokens.Count > 0) {
                            var sent = await pushSender.SendEmergencyAsync(tokens, notification.NotificationId,
                                notification.Title, notification.Content,
                                notification.CreatedByStaff?.FullName ?? "Dispatcher", "Dispatcher",
                                notification.CreatedAt, notification.NotificationType, ct,
                                notification.TargetType, notification.TargetId);
                            if (sent.FailedCount > 0)
                                logger.LogWarning("FCM rejected {FailedCount} assignment push requests for {AssignmentId}.",
                                    sent.FailedCount, result.AssignmentId);
                        } else {
                            logger.LogInformation("No active FCM token for Supporter {SupporterId} on assignment {AssignmentId}.",
                                request.SupporterId, result.AssignmentId);
                        }
                    } catch (Exception exception) when (exception is not OperationCanceledException) {
                        logger.LogWarning(exception, "Assignment {AssignmentId} was saved but FCM delivery failed.",
                            result.AssignmentId);
                    }
                }
            }
            await PublishPerformanceChangedAsync(
                request.SupporterId,
                result.AssignmentId,
                "assignment_created",
                ct);
            await PublishAssignmentAsync(result, ct);
            return result;
        } catch (PersistenceConflictException) { throw new ConflictException("An active assignment already exists. Refresh assignments."); }
    }
    public async Task<SupportAssignment> RespondAsync(Guid owner, Guid assignment, bool accept, CancellationToken ct)
    {
        if (accept) {
            var invitation = await repository.FindAsync(assignment, ct);
            if (invitation is null || invitation.SupporterUserId != owner || invitation.DispatcherStaffId is null)
                throw new KeyNotFoundException("Assignment not found.");
            if (invitation.Status is not ("pending" or "accepted" or "en_route" or "arrived" or "reserved" or "pending_review"))
                throw new ConflictException("This invitation can no longer be accepted.");
            if (rescueService is null) throw new InvalidOperationException("Rescue acceptance is unavailable.");
            await rescueService.AcceptAsync(owner, invitation.SosRequestId, ct);
            var accepted = await repository.FindAsync(assignment, ct) ?? throw new KeyNotFoundException("Assignment not found.");
            return Map(accepted);
        }
        var result = await work.ExecuteAsync($"coordination:supporter:{owner:N}", async token => {
            var row = await repository.FindAsync(assignment, token);
            if (row == null || row.SupporterUserId != owner || row.DispatcherStaffId == null) throw new KeyNotFoundException("Assignment not found.");
            var desired = "declined";
            if (row.Status == desired) return Map(row);
            await repository.LockSosAsync(row.SosRequestId, token);
            if (row.Status != "pending") throw new ConflictException("This request has already been answered. Refresh requests.");
            if (row.SosRequest.Status is not ("pending" or "active")) throw new ConflictException("This SOS is no longer active.");
            row.Status = desired; row.RespondedAt = clock.GetUtcNow().UtcDateTime;
            return Map(row);
        }, ct);
        await PublishPerformanceChangedAsync(
            owner,
            assignment,
            accept ? "assignment_accepted" : "assignment_declined",
            ct);
        await PublishAssignmentAsync(result, ct);
        return result;
    }

    private async Task PublishAssignmentAsync(SupportAssignment assignment, CancellationToken ct) {
        if (sosRealtime is null) return;
        try { await sosRealtime.PublishRescueStatusChangedAsync(assignment.SosRequestId, assignment.AssignmentId, assignment.Status, ct); }
        catch (Exception exception) { logger.LogWarning(exception, "Assignment was saved but realtime update failed."); }
    }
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
    private static SupportAssignment Map(RescueRequest a) => new(a.RescueRequestId,a.SosRequestId,a.SupporterUserId,a.SupporterUser.FullName,a.SosRequest.RequesterUser.FullName,a.Status,a.AssignedAt,a.RespondedAt,(a.SosRequest.LastLocation ?? a.SosRequest.Location).Y,(a.SosRequest.LastLocation ?? a.SosRequest.Location).X,a.AdditionalRescueRequestId,
        string.Equals(a.SupporterUser.SupporterStatus, "probation", StringComparison.OrdinalIgnoreCase)
            ? "RECOVERY_MISSION"
            : a.AdditionalRescueRequestId is null ? "DISPATCHER_INVITATION" : "REINFORCEMENT");
}
