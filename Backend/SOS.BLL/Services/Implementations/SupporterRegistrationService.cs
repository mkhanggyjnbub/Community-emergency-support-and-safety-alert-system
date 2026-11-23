using SOS.BLL.DTOs.SupporterRegistration;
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
    ICredibilityAccessService? credibilityAccess = null) : ISupporterRegistrationService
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
        return new(verified, verified && canApplyByCredibility && user.UserType == "Customer" && !pending && latest?.Status != "approved", user.UserType, latest == null ? null : Map(latest));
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
                if ((await registrations.LatestAsync(userId, token))?.Status == "approved") throw new ConflictException("Your Supporter application has already been approved.");
                var row = new SupporterRegistration { RegistrationId = Guid.CreateVersion7(), AppUserId = userId, Reason = reason, SubmittedAt = DateTime.UtcNow, Status = "pending" };
                registrations.Add(row);
                if (notifications is not null) {
                    var reviewers = await staff.GetStaffsAsync("Dispatcher", "active", null, token);
                    notice = new Notification {
                        NotificationId = Guid.CreateVersion7(), CreatedByAppUserId = userId,
                        NotificationType = NotificationConstants.SupporterApplicationSubmittedType,
                        Title = "New Supporter application",
                        Content = $"{user.FullName} submitted a Supporter application. Please review the application.",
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
        if (!approve && (reason == null || reason.Length > 1000)) throw new RequestValidationException("Provide a rejection reason of up to 1000 characters.");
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
                    applicant.UserType = "Supporter"; applicant.SupporterStatus = "active"; applicant.UpdatedAt = now;
                    await performance.InitializePointsIfMissingAsync(
                        applicant.AppUserId, SupporterPointDefaults.InitialBalance, now, token);
                    await devices.RevokeAllAsync(applicant.AppUserId, false, now, token);
                    foreach (var purpose in new[] { "otp", "password_reset", "email_verification" })
                        await tokens.InvalidateAsync(applicant.AppUserId, false, purpose, now, token);
                }
            }
            row.Status = approve ? "approved" : "rejected"; row.ReviewedAt = now; row.ReviewedByStaffId = admin;
            row.RejectionReason = approve ? null : reason;
            if (notifications is not null) {
                notice = new Notification {
                    NotificationId = Guid.CreateVersion7(), CreatedByStaffId = admin,
                    NotificationType = NotificationConstants.SupporterApplicationResultType,
                    Title = approve ? "Supporter application approved" : "Supporter application not approved",
                    Content = approve ? "Congratulations! Your Supporter application has been approved. Sign in again to access your Supporter features."
                        : $"We are sorry, your Supporter application was not approved. Reason: {row.RejectionReason}",
                    TargetType = "supporter_registration", TargetId = row.RegistrationId, CreatedAt = now, SentAt = now,
                    NotificationRecipients = [new NotificationRecipient { RecipientId = Guid.CreateVersion7(), AppUserId = row.AppUserId, DeliveryStatus = "pending" }]
                };
                await notifications.AddAsync(notice, token);
            }
            return Map(row);
        }, ct);
        await PublishNoticeAsync(notice, ct);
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
    private static SupporterRegistrationDetail Detail(SupporterRegistrationInfo r) => new(Map(r.Registration), r.Registration.AppUserId,
        r.ApplicantName, r.Email, r.Phone, r.Role, r.AccountStatus, r.IsEkycVerified, r.ReviewerName);
    private static SupporterRegistrationResponse Map(SupporterRegistration r) => new(r.RegistrationId, r.Status, r.Reason, r.SubmittedAt, r.ReviewedAt, r.RejectionReason);
    private static bool IsSuspended(AppUser user) =>
        AccountSuspensionState.IsSuspended(user, DateTime.UtcNow);
}
