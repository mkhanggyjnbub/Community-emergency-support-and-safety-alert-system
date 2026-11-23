using SOS.BLL.DTOs.SupporterRegistration;
using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.Mappings;
using SOS.Shared.Constants;
using Microsoft.Extensions.Logging;
using SOS.BLL.Policies.Credibility;
namespace SOS.BLL.Services.Implementations;
public sealed class SupporterRegistrationService(IUserRepository users, ISupporterRegistrationRepository registrations, IAuthUnitOfWork work, IStaffRepository staff, ILoginDeviceRepository devices, IAuthTokenRepository tokens,
    ISupporterPerformanceRepository performance,
    INotificationRepository? notifications = null, INotificationRealtimePublisher? realtime = null, ILogger<SupporterRegistrationService>? logger = null,
    CredibilityAccessPolicy? credibilityPolicy = null,
    ICredibilityAccessService? credibilityAccess = null,
    ISupporterLifecycleRepository? lifecycle = null,
    ICredibilitySupportRealtimePublisher? credibilityRealtime = null) : ISupporterRegistrationService
{
    private async Task<AppUser> ActiveUser(Guid id, CancellationToken ct)
    {
        var user = await users.FirstOrDefaultAsync(u => u.AppUserId == id, ct) ?? throw new KeyNotFoundException("Account not found.");
        if (user.Status != "active") throw new ForbiddenException("An active account is required.");
        return user;
    }
    private Task<bool> Verified(Guid id, CancellationToken ct) => users.ExistsAsync(u => u.AppUserId == id && u.EkycVerifications.Any(e => e.Status == "approved"), ct);
    public async Task<SupporterRegistrationState> GetStateAsync(Guid userId, CancellationToken ct)
    {
        var user = await ActiveUser(userId, ct);
        var verified = await Verified(userId, ct);
        var latest = await registrations.LatestAsync(userId, ct);
        var pending = await registrations.HasPendingAsync(userId, ct);
        var canApplyByCredibility = credibilityAccess is not null
            ? (await credibilityAccess.CheckAsync(userId, CredibilityFeatureCodes.SupporterRegister, ct)).IsAllowed
            : credibilityPolicy?.Evaluate(
                CredibilityFeatureCodes.SupporterRegister, user.CredibilityScore, IsSuspended(user),
                string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase)).IsAllowed ?? true;
        var isReinstatement = IsDemotedCustomer(user);
        var lifecycleEligible = !isReinstatement || await IsReinstatementEligibleAsync(user, null, ct);
        var previousApprovalBlocks = !isReinstatement && latest?.Status == "approved";
        var cooldownUntil = isReinstatement ? await GetCooldownUntilAsync(user.AppUserId, ct) : null;
        var eligibilityMessage = isReinstatement && !lifecycleEligible
            ? user.CredibilityScore < 80
                ? "Credibility Score must be at least 80 for Supporter reinstatement."
                : cooldownUntil.HasValue && cooldownUntil > DateTime.UtcNow
                    ? $"Supporter reinstatement is available after {cooldownUntil:O}."
                    : "The account is not currently eligible for Supporter reinstatement."
            : null;
        return new(verified,
            verified && canApplyByCredibility && lifecycleEligible &&
            user.UserType == "Customer" && !pending && !previousApprovalBlocks,
            user.UserType, latest == null ? null : Map(latest),
            isReinstatement ? "reinstatement" : "initial", cooldownUntil, eligibilityMessage);
    }
    public async Task<SupporterRegistrationResponse> CreateAsync(Guid userId, CreateSupporterRegistrationRequest request, CancellationToken ct)
    {
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason?.Length > 1000) throw new RequestValidationException("Your reason must be no longer than 1000 characters.");
        Notification? notice = null;
        try {
            var result = await work.ExecuteAsync($"auth:owner:{userId:N}", async token => {
                var user = await ActiveUser(userId, token);
                if (credibilityAccess is not null)
                    await credibilityAccess.EnsureAllowedAsync(userId, CredibilityFeatureCodes.SupporterRegister, token);
                else
                    credibilityPolicy?.EnsureAllowed(CredibilityFeatureCodes.SupporterRegister,
                        user.CredibilityScore, IsSuspended(user), true);
                if (user.UserType != "Customer") throw new ConflictException("Only Customer accounts can apply to become a Supporter.");
                if (!await Verified(userId, token)) throw new ForbiddenException("Verify your identity through eKYC before applying to become a Supporter.");
                if (await registrations.HasPendingAsync(userId, token)) throw new ConflictException("You already have a pending Supporter application.");
                var isReinstatement = IsDemotedCustomer(user);
                var demotion = isReinstatement
                    ? await RequireEligibleReinstatementAsync(user, null, token)
                    : null;
                if (!isReinstatement && (await registrations.LatestAsync(userId, token))?.Status == "approved")
                    throw new ConflictException("Your initial Supporter application has already been approved.");
                var lifecycleData = isReinstatement
                    ? await lifecycle!.GetRegistrationDataAsync(userId, token)
                    : null;
                var row = new SupporterRegistration {
                    RegistrationId = Guid.CreateVersion7(), AppUserId = userId, Reason = reason,
                    SubmittedAt = DateTime.UtcNow, Status = "pending",
                    ApplicationType = isReinstatement ? "reinstatement" : "initial",
                    DemotionEventId = demotion?.EventId,
                    SupportPointsAtSubmission = lifecycleData?.CurrentSupportPoints,
                    CredibilityScoreAtSubmission = user.CredibilityScore
                };
                registrations.Add(row);
                if (notifications is not null) {
                    var reviewers = await staff.GetStaffsAsync("Dispatcher", "active", null, token);
                    notice = new Notification {
                        NotificationId = Guid.CreateVersion7(), CreatedByAppUserId = userId,
                        NotificationType = NotificationConstants.SupporterApplicationSubmittedType,
                        Title = isReinstatement ? "Supporter reinstatement request" : "New Supporter application",
                        Content = isReinstatement
                            ? $"{user.FullName} requested reinstatement of Supporter access. Please review the request."
                            : $"{user.FullName} submitted a Supporter application. Please review the application.",
                        TargetType = "supporter_registration", TargetId = row.RegistrationId,
                        CreatedAt = row.SubmittedAt, SentAt = row.SubmittedAt,
                        NotificationRecipients = reviewers.Where(s => s.Position == "Dispatcher" && s.Status == "active")
                            .Select(s => s.StaffId).Distinct().Select(id => new NotificationRecipient {
                                RecipientId = Guid.CreateVersion7(), StaffId = id, DeliveryStatus = "pending"
                            }).ToList()
                    };
                    if (notice.NotificationRecipients.Count > 0) await notifications.AddAsync(notice, token);
                }
                return Map(row);
            }, ct);
            await PublishNoticeAsync(notice, ct);
            return result;
        } catch (PersistenceConflictException) { throw new ConflictException("You already have a pending Supporter application."); }
    }

    public async Task<SupporterRegistrationList> ListAsync(string? status, string? search, int page, int size, CancellationToken ct)
    {
        status = string.IsNullOrWhiteSpace(status) || status == "all" ? null : status.Trim().ToLowerInvariant();
        search = search?.Trim().ToLowerInvariant() ?? "";
        if (status is not (null or "pending" or "approved" or "rejected") || page < 1 || page > 100000 || size < 1 || size > 100 || search.Length > 200)
            throw new RequestValidationException("Invalid application filters or pagination.");
        var result = await registrations.ListAsync(status, search, page, size, ct);
        return new(result.Items.Select(Detail).ToArray(), result.Total, page, size);
    }
    public async Task<SupporterRegistrationDetail> DetailAsync(Guid id, Guid? owner, CancellationToken ct) =>
        Detail(await registrations.DetailAsync(id, owner, ct) ?? throw new KeyNotFoundException("Supporter application not found."));
    public async Task<SupporterRegistrationResponse> ReviewAsync(Guid id, Guid admin, bool approve, string? reason, CancellationToken ct)
    {
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason == null || reason.Length > 1000)
            throw new RequestValidationException("Provide a review reason of up to 1000 characters.");
        var discovered = await registrations.FindAsync(id, false, ct) ?? throw new KeyNotFoundException("Supporter application not found.");
        Notification? notice = null;
        var result = await work.ExecuteAsync($"auth:owner:{discovered.AppUserId:N}", async token => {
            var actor = await staff.FirstOrDefaultAsync(s => s.StaffId == admin, token);
            if (actor?.Position != "Dispatcher" || actor.Status != "active") throw new ForbiddenException("Only an active Dispatcher can review applications.");
            var row = await registrations.FindAsync(id, true, token) ?? throw new KeyNotFoundException("Supporter application not found.");
            if (row.Status != "pending") throw new ConflictException("This application has already been reviewed. Refresh its details.");
            var now = DateTime.UtcNow;
            if (approve) {
                var applicant = await ActiveUser(row.AppUserId, token);
                if (credibilityAccess is not null)
                    await credibilityAccess.EnsureAllowedAsync(applicant.AppUserId, CredibilityFeatureCodes.SupporterRegister, token);
                else
                    credibilityPolicy?.EnsureAllowed(CredibilityFeatureCodes.SupporterRegister,
                        applicant.CredibilityScore, IsSuspended(applicant), true);
                if (!await Verified(row.AppUserId, token)) throw new ConflictException("The applicant must have a verified eKYC record before approval.");
                if (applicant.UserType is not ("Customer" or "Supporter")) throw new ConflictException("This account cannot become a Supporter.");
                if (applicant.UserType == "Customer") {
                    if (row.ApplicationType == "reinstatement")
                    {
                        await RequireEligibleReinstatementAsync(applicant, row.DemotionEventId, token);
                        await lifecycle!.ReinstateAsync(
                            applicant, row, admin,
                            reason ?? "Dispatcher approved Supporter reinstatement.",
                            now, token);
                    }
                    else
                    {
                        applicant.UserType = "Supporter";
                        applicant.SupporterStatus = "active";
                        applicant.UpdatedAt = now;
                        await performance.InitializePointsIfMissingAsync(
                            applicant.AppUserId, SupporterPointDefaults.InitialBalance, now, token);
                    }
                    await devices.RevokeAllAsync(applicant.AppUserId, false, now, token);
                    foreach (var purpose in new[] { "otp", "password_reset", "email_verification" })
                        await tokens.InvalidateAsync(applicant.AppUserId, false, purpose, now, token);
                }
            }
            row.Status = approve ? "approved" : "rejected"; row.ReviewedAt = now; row.ReviewedByStaffId = admin;
            row.ReviewNote = reason;
            row.RejectionReason = approve ? null : reason;
            if (notifications is not null) {
                notice = new Notification {
                    NotificationId = Guid.CreateVersion7(), CreatedByStaffId = admin,
                    NotificationType = NotificationConstants.SupporterApplicationResultType,
                    Title = approve ? "Supporter application approved" : "Supporter application not approved",
                    Content = approve
                        ? row.ApplicationType == "reinstatement"
                            ? "Your Supporter access has been reinstated in probation status with 50 Support Points. Sign in again to continue."
                            : "Congratulations! Your Supporter application has been approved. Sign in again to access your Supporter features."
                        : $"We are sorry, your Supporter application was not approved. Reason: {row.RejectionReason}",
                    TargetType = "supporter_registration", TargetId = row.RegistrationId, CreatedAt = now, SentAt = now,
                    NotificationRecipients = [new NotificationRecipient { RecipientId = Guid.CreateVersion7(), AppUserId = row.AppUserId, DeliveryStatus = "pending" }]
                };
                await notifications.AddAsync(notice, token);
            }
            return Map(row);
        }, ct);
        await PublishNoticeAsync(notice, ct);
        if (approve && credibilityRealtime is not null)
        {
            await RealtimePublishHelper.TryPublishAsync(
                () => credibilityRealtime.PublishSupporterLifecycleChangedAsync(
                    new AccountMetricChangedDto(
                        Guid.NewGuid(), discovered.AppUserId,
                        discovered.ApplicationType == "reinstatement"
                            ? "reinstated"
                            : "supporter_registration_approved",
                        discovered.RegistrationId, DateTime.UtcNow),
                    ct),
                logger,
                CredibilityRealtimeConstants.SupporterLifecycleChangedEvent,
                discovered.RegistrationId,
                ct);
        }
        return result;
    }
    private async Task PublishNoticeAsync(Notification? notice, CancellationToken ct)
    {
        if (notice is null || realtime is null) return;
        foreach (var recipient in notice.NotificationRecipients) {
            try {
                if (recipient.AppUserId is Guid user) await realtime.PublishToUserAsync(user, notice.ToQueuedResponse(), ct);
                else if (recipient.StaffId is Guid reviewer) await realtime.PublishToStaffAsync(reviewer, notice.ToQueuedResponse(), ct);
            } catch (Exception) { logger?.LogWarning("Supporter application was saved but its realtime notification could not be delivered."); }
        }
    }
    private static SupporterRegistrationDetail Detail(SupporterRegistrationInfo r)
    {
        var demotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(r.LifecycleData);
        var demotionCount = SupporterLifecycleJson.DemotionCount(r.LifecycleData);
        var recentCount = SupporterLifecycleJson.DemotionCount(
            r.LifecycleData, DateTime.UtcNow.AddMonths(-12));
        var waitDays = recentCount >= 3 ? 90 : demotionCount >= 2 ? 60 : demotionCount > 0 ? 30 : 0;
        return new(Map(r.Registration), r.Registration.AppUserId,
            r.ApplicantName, r.Email, r.Phone, r.Role, r.AccountStatus,
            r.IsEkycVerified, r.ReviewerName, r.CurrentSupportPoints,
            r.CredibilityScore, demotionCount, demotion?.EffectiveAt,
            demotion?.Reason, demotion?.EffectiveAt.AddDays(waitDays));
    }
    private static SupporterRegistrationResponse Map(SupporterRegistration r) => new(
        r.RegistrationId, r.Status, r.Reason, r.SubmittedAt, r.ReviewedAt,
        r.RejectionReason, r.ApplicationType, r.DemotionEventId,
        r.SupportPointsAtSubmission, r.CredibilityScoreAtSubmission, r.ReviewNote);

    private async Task<bool> IsReinstatementEligibleAsync(
        AppUser user,
        Guid? expectedDemotionEventId,
        CancellationToken cancellationToken)
    {
        if (lifecycle is null || user.CredibilityScore < 80) return false;
        if (await lifecycle.HasPendingPointRestoreAsync(user.AppUserId, cancellationToken)) return false;
        var data = await lifecycle.GetRegistrationDataAsync(user.AppUserId, cancellationToken);
        if (data is null) return false;
        var demotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(data.LifecycleData);
        if (demotion is null || expectedDemotionEventId.HasValue && demotion.EventId != expectedDemotionEventId)
            return false;
        var count = SupporterLifecycleJson.DemotionCount(data.LifecycleData);
        var recentCount = SupporterLifecycleJson.DemotionCount(
            data.LifecycleData, DateTime.UtcNow.AddMonths(-12));
        var waitDays = recentCount >= 3 ? 90 : count >= 2 ? 60 : 30;
        return DateTime.UtcNow >= demotion.EffectiveAt.AddDays(waitDays);
    }

    private async Task<SupporterDemotionSnapshot> RequireEligibleReinstatementAsync(
        AppUser user,
        Guid? expectedDemotionEventId,
        CancellationToken cancellationToken)
    {
        if (lifecycle is null)
            throw new InvalidOperationException("Supporter lifecycle persistence is unavailable.");
        if (user.CredibilityScore < 80)
            throw new ForbiddenException("Credibility Score must be at least 80 for Supporter reinstatement.");
        if (await lifecycle.HasPendingPointRestoreAsync(user.AppUserId, cancellationToken))
            throw new ConflictException(
                "Resolve pending Support Point restoration requests before applying for reinstatement.");
        var data = await lifecycle.GetRegistrationDataAsync(user.AppUserId, cancellationToken)
            ?? throw new ConflictException("The demoted account has no Supporter lifecycle data.");
        var demotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(data.LifecycleData)
            ?? throw new ConflictException("No unreinstated demotion event was found.");
        if (expectedDemotionEventId.HasValue && expectedDemotionEventId != demotion.EventId)
            throw new ConflictException("The application is no longer linked to the latest demotion event.");
        var total = SupporterLifecycleJson.DemotionCount(data.LifecycleData);
        var recent = SupporterLifecycleJson.DemotionCount(data.LifecycleData, DateTime.UtcNow.AddMonths(-12));
        var waitDays = recent >= 3 ? 90 : total >= 2 ? 60 : 30;
        if (DateTime.UtcNow < demotion.EffectiveAt.AddDays(waitDays))
            throw new ForbiddenException($"Supporter reinstatement is available after {demotion.EffectiveAt.AddDays(waitDays):O}.");
        return demotion;
    }

    private async Task<DateTime?> GetCooldownUntilAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (lifecycle is null) return null;
        var data = await lifecycle.GetRegistrationDataAsync(userId, cancellationToken);
        if (data is null) return null;
        var demotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(data.LifecycleData);
        if (demotion is null) return null;
        var total = SupporterLifecycleJson.DemotionCount(data.LifecycleData);
        var recent = SupporterLifecycleJson.DemotionCount(
            data.LifecycleData, DateTime.UtcNow.AddMonths(-12));
        return demotion.EffectiveAt.AddDays(recent >= 3 ? 90 : total >= 2 ? 60 : 30);
    }

    private static bool IsDemotedCustomer(AppUser user) =>
        string.Equals(user.UserType, "Customer", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(user.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase);
    private static bool IsSuspended(AppUser user) =>
        AccountSuspensionState.IsSuspended(user, DateTime.UtcNow);
}
