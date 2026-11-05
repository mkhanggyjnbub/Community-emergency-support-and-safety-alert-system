using SOS.BLL.DTOs.SupporterRegistration;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
using SOS.DAL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
namespace SOS.BLL.Services.Implementations;
public sealed class SupporterRegistrationService(IUserRepository users, ISupporterRegistrationRepository registrations, IAuthUnitOfWork work, IStaffRepository staff, ILoginDeviceRepository devices, IAuthTokenRepository tokens) : ISupporterRegistrationService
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
        return new(verified, verified && user.UserType == "Customer" && !pending && latest?.Status != "approved", user.UserType, latest == null ? null : Map(latest));
    }
    public async Task<SupporterRegistrationResponse> CreateAsync(Guid userId, CreateSupporterRegistrationRequest request, CancellationToken ct)
    {
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason?.Length > 1000) throw new RequestValidationException("Your reason must be no longer than 1000 characters.");
        try {
            return await work.ExecuteAsync($"auth:owner:{userId:N}", async token => {
                var user = await ActiveUser(userId, token);
                if (user.UserType != "Customer") throw new ConflictException("Only Customer accounts can apply to become a Supporter.");
                if (!await Verified(userId, token)) throw new ForbiddenException("Verify your identity through eKYC before applying to become a Supporter.");
                if (await registrations.HasPendingAsync(userId, token)) throw new ConflictException("You already have a pending Supporter application.");
                if ((await registrations.LatestAsync(userId, token))?.Status == "approved") throw new ConflictException("Your Supporter application has already been approved.");
                var row = new SupporterRegistration { RegistrationId = Guid.CreateVersion7(), AppUserId = userId, Reason = reason, SubmittedAt = DateTime.UtcNow, Status = "pending" };
                registrations.Add(row);
                return Map(row);
            }, ct);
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
        return await work.ExecuteAsync($"auth:owner:{discovered.AppUserId:N}", async token => {
            var actor = await staff.FirstOrDefaultAsync(s => s.StaffId == admin, token);
            if (actor?.Position != "Administrator" || actor.Status != "active") throw new ForbiddenException("Only an active Administrator can review applications.");
            var row = await registrations.FindAsync(id, true, token) ?? throw new KeyNotFoundException("Supporter application not found.");
            if (row.Status != "pending") throw new ConflictException("This application has already been reviewed. Refresh its details.");
            var now = DateTime.UtcNow;
            if (approve) {
                var applicant = await ActiveUser(row.AppUserId, token);
                if (!await Verified(row.AppUserId, token)) throw new ConflictException("The applicant must have a verified eKYC record before approval.");
                if (applicant.UserType is not ("Customer" or "Supporter")) throw new ConflictException("This account cannot become a Supporter.");
                if (applicant.UserType == "Customer") {
                    applicant.UserType = "Supporter"; applicant.SupporterStatus = "active"; applicant.UpdatedAt = now;
                    // Existing promotion trigger initializes 100 points; never reset an existing Supporter's balance/status.
                    await devices.RevokeAllAsync(applicant.AppUserId, false, now, token);
                    foreach (var purpose in new[] { "otp", "password_reset", "email_verification" })
                        await tokens.InvalidateAsync(applicant.AppUserId, false, purpose, now, token);
                }
            }
            row.Status = approve ? "approved" : "rejected"; row.ReviewedAt = now; row.ReviewedByStaffId = admin;
            row.RejectionReason = approve ? null : reason;
            return Map(row);
        }, ct);
    }
    private static SupporterRegistrationDetail Detail(SupporterRegistrationInfo r) => new(Map(r.Registration), r.Registration.AppUserId,
        r.ApplicantName, r.Email, r.Phone, r.Role, r.AccountStatus, r.IsEkycVerified, r.ReviewerName);
    private static SupporterRegistrationResponse Map(SupporterRegistration r) => new(r.RegistrationId, r.Status, r.Reason, r.SubmittedAt, r.ReviewedAt, r.RejectionReason);
}
