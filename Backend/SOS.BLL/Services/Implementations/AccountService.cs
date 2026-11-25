using SOS.BLL.DTOs.Account;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.BLL.Exceptions;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Exceptions;
using SOS.BLL.Mappings;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class AccountService(
    IUserRepository _userRepository, IStaffRepository _staffRepository, IPasswordHasher _passwordHasher,
    ILoginDeviceRepository devices, IAuthTokenRepository tokens, IAuthUnitOfWork unitOfWork, TimeProvider time,
    IRequestValidator<AccountListRequest> listValidator, IRequestValidator<CreateAccountRequest> createValidator,
    IRequestValidator<UpdateAccountBasicInfoRequest> profileValidator,
    IRequestValidator<UpdateAccountStatusRequest> statusValidator, ISupporterPerformanceRepository performance) : IAccountService
{
    public async Task<PromoteSupporterResponse?> PromoteToSupporterAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new RequestValidationException("A user account code is required.");
        code = code.Trim();
        var discovered = await _userRepository.FirstOrDefaultAsync(u => u.ConnectionCode == code, cancellationToken);
        if (discovered is null) return null;
        return await WriteAsync<PromoteSupporterResponse?>($"auth:owner:{discovered.AppUserId:N}", async ct =>
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.AppUserId == discovered.AppUserId && u.ConnectionCode == code, ct);
            if (user is null) return null;
            if (user.Status != "active") throw new ConflictException("Only an active Customer account can be promoted to Supporter.");
            // Repeated requests must not reset points or reactivate a suspended Supporter.
            if (user.UserType == "Supporter") return new(user.AppUserId, user.ConnectionCode, user.UserType, user.SupporterStatus, false);
            if (user.UserType != "Customer") throw new ConflictException("Only Customer accounts can be promoted to Supporter.");
            if (string.Equals(user.SupporterStatus, "demoted", StringComparison.OrdinalIgnoreCase))
                throw new ConflictException(
                    "A demoted former Supporter must use the Supporter reinstatement workflow.");
            var now = time.GetUtcNow().UtcDateTime;
            user.UserType = "Supporter";
            user.SupporterStatus = "active";
            user.UpdatedAt = now;
            await performance.InitializePointsIfMissingAsync(user.AppUserId, SupporterPointDefaults.InitialBalance, now, ct);
            // Revoke old sessions so role claims cannot remain Customer after promotion.
            await RevokeAsync(user.AppUserId, "user", now, ct);
            return new(user.AppUserId, user.ConnectionCode, user.UserType, user.SupporterStatus, true);
        }, cancellationToken);
    }

    public async Task<AccountListResponse> GetAccountsAsync(AccountListRequest request, CancellationToken cancellationToken = default)
    {
        listValidator.ValidateAndThrow(request);
        var type = AccountRules.Type(request.Type);
        var search = request.Search?.Trim().ToLowerInvariant() ?? "";
        var hasEkycFilter = request.Ekyc.HasValue;
        var ekyc = request.Ekyc.GetValueOrDefault();
        var role = request.Role;
        var status = request.Status;
        if (type == "user")
        {
            var (items, count) = await _userRepository.GetPageAsync(
                u => (string.IsNullOrEmpty(role) || u.UserType == role)
                    && (string.IsNullOrEmpty(status) ? u.Status != "deleted" : u.Status == status)
                    && (search == "" || u.FullName.ToLower().Contains(search) || u.Email.ToLower().Contains(search) || u.ConnectionCode.ToLower().Contains(search))
                    && (!hasEkycFilter || u.EkycVerifications.Any(e => e.Status == "approved") == ekyc),
                u => u.ConnectionCode, request.Page, request.PageSize, cancellationToken, u => u.EkycVerifications, u => u.SupporterPerformance!);
            return new(items.Select(u => new AccountResponse { Id = u.AppUserId, Code = u.ConnectionCode, FullName = u.FullName, Email = u.Email,
                Role = u.UserType, Status = u.Status, AccountType = "User", HasEkyc = u.EkycVerifications.Any(e => e.Status == "approved"),
                CredibilityScore = u.CredibilityScore, SupportPoints = u.SupporterPerformance?.CurrentSupportPoints }).ToArray(), count, request.Page, request.PageSize);
        }
        var (staff, total) = await _staffRepository.GetPageAsync(
            s => (string.IsNullOrEmpty(role) || s.Position == role)
                && (string.IsNullOrEmpty(status) ? s.Status != "deleted" : s.Status == status)
                && (search == "" || s.FullName.ToLower().Contains(search) || s.Email.ToLower().Contains(search) || s.StaffCode.ToLower().Contains(search)),
            s => s.StaffCode, request.Page, request.PageSize, cancellationToken);
        return new(staff.Select(s => new AccountResponse { Id = s.StaffId, Code = s.StaffCode, FullName = s.FullName, Email = s.Email,
            Role = s.Position, Status = s.Status, AccountType = "Staff" }).ToArray(), total, request.Page, request.PageSize);
    }

    public async Task<AccountDetailResponse?> GetAccountDetailAsync(
        string code,
        string accountType,
        CancellationToken cancellationToken = default)
    {
        accountType = AccountRules.Type(accountType);
        if (accountType.Equals("user", StringComparison.OrdinalIgnoreCase))
        {
            var user = await _userRepository.GetDetailByCodeAsync(code, cancellationToken);
            if (user == null) return null;

            var ekyc = user.EkycVerifications.OrderByDescending(e => e.SubmittedAt).FirstOrDefault();

            return new AccountDetailResponse
            {
                Id = user.AppUserId,
                AccountType = "User",
                Code = user.ConnectionCode,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Role = user.UserType,
                Status = user.Status,
                CanRestoreRegistration = await CanRestoreRegistrationAsync(user, cancellationToken),
                AvatarUrl = user.AvatarUrl,
                JoinedAt = user.CreatedAt,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                Address = user.Address,
                HasEkyc = user.EkycVerifications.Any(e => e.Status == "approved"),
                EkycStatus = ekyc?.Status,
                EkycDocumentReference = ekyc?.DocumentReference,
                EkycSubmittedAt = ekyc?.SubmittedAt,
                CredibilityScore = user.CredibilityScore,
                SupportPoints = user.SupporterPerformance?.CurrentSupportPoints,
                TasksDone = user.SupporterPerformance is null ? null : user.SupporterPerformance.CompletedRescues + user.SupporterPerformance.CancelledRescues,
                TasksResolved = user.SupporterPerformance?.CompletedRescues,
                AvgResponseSeconds = user.SupporterPerformance?.AverageResponseSeconds,
                SupporterStatus = user.SupporterStatus,
                SupporterLifecycle = user.ToLifecycleSummary(time.GetUtcNow().UtcDateTime)
            };
        }
        else if (accountType.Equals("staff", StringComparison.OrdinalIgnoreCase))
        {
            var staff = await _staffRepository.GetDetailByCodeAsync(code, cancellationToken);
            if (staff == null) return null;

            return new AccountDetailResponse
            {
                Id = staff.StaffId,
                AccountType = "Staff",
                Code = staff.StaffCode,
                FullName = staff.FullName,
                Email = staff.Email,
                PhoneNumber = staff.PhoneNumber,
                Role = staff.Position,
                Status = staff.Status,
                AvatarUrl = staff.AvatarUrl,
                JoinedAt = staff.CreatedAt,
                AssignedArea = staff.AssignedArea,
                HasEkyc = false // Staff do not undergo EKYC in this system
            };
        }

        throw new RequestValidationException("Invalid account type.");
    }

    public async Task<bool> UpdateAccountBasicInfoAsync(string code, string accountType, UpdateAccountBasicInfoRequest request, CancellationToken cancellationToken = default)
    {
        profileValidator.ValidateAndThrow(request);
        var type = AccountRules.Type(accountType);
        var detail = await GetAccountDetailAsync(code, type, cancellationToken);
        if (detail is null) return false;
        return await WriteAsync($"auth:email-write|auth:owner:{detail.Id:N}", async ct =>
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var phone = NormalizePhone(request.PhoneNumber);
            await EnsureUniqueAsync(type, email, phone, detail.Id, ct);
            var now = time.GetUtcNow().UtcDateTime;
            bool emailChanged;
            if (type == "user")
            {
                var user = await _userRepository.FirstOrDefaultAsync(u => u.ConnectionCode == code, ct);
                if (user is null) return false;
                emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
                if (emailChanged && !string.IsNullOrEmpty(user.GoogleSub))
                    throw new RequestValidationException("A Google-linked email cannot be changed through account management.");
                user.FullName = request.FullName.Trim(); user.Email = email; user.PhoneNumber = phone;
                user.DateOfBirth = request.DateOfBirth; user.Gender = request.Gender; user.Address = request.Address; user.UpdatedAt = now;
                if (emailChanged) user.EmailVerifiedAt = null;
            }
            else
            {
                var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffCode == code, ct);
                if (staff is null) return false;
                emailChanged = !string.Equals(staff.Email, email, StringComparison.OrdinalIgnoreCase);
                if (emailChanged && !string.IsNullOrEmpty(staff.GoogleSub))
                    throw new RequestValidationException("A Google-linked email cannot be changed through account management.");
                staff.FullName = request.FullName.Trim(); staff.Email = email; staff.PhoneNumber = phone; staff.UpdatedAt = now;
                if (emailChanged) staff.EmailVerifiedAt = null;
            }
            if (emailChanged) await RevokeAsync(detail.Id, type, now, ct);
            return true;
        }, cancellationToken);
    }

    public async Task<bool> UpdateAccountStatusAsync(string code, string accountType, UpdateAccountStatusRequest request, CancellationToken cancellationToken = default, Guid? actorId = null)
    {
        statusValidator.ValidateAndThrow(request);
        var type = AccountRules.Type(accountType);
        var detail = await GetAccountDetailAsync(code, type, cancellationToken);
        if (detail is null) return false;
        return await WriteAsync(type == "staff" ? $"auth:staff-status|auth:owner:{detail.Id:N}" : $"auth:owner:{detail.Id:N}", async ct =>
        {
            var status = request.Status.ToLowerInvariant();
            if (type == "staff" && detail.Id == actorId && status != "active")
                throw new RequestValidationException("You cannot deactivate your own staff account.");
            var now = time.GetUtcNow().UtcDateTime;
            if (type == "user")
            {
                var user = await _userRepository.FirstOrDefaultAsync(u => u.ConnectionCode == code, ct);
                if (user is null) return false;
                RejectPendingDeactivation(user.Status, status);
                if (status != "active" && user.Status != "pending")
                {
                    var canRestoreRegistration = await CanRestoreRegistrationAsync(user, ct);
                    if (status == "pending" && !canRestoreRegistration)
                        throw new RequestValidationException("Only a suspended or deleted registration awaiting its first email verification can be restored to pending.");
                    if (status != "pending" && canRestoreRegistration)
                        throw new RequestValidationException("Restore this registration before making another status change.");
                }
                if (status == "active" && user.EmailVerifiedAt is null)
                    throw new RequestValidationException("Pending registration must verify its email before activation.");
                user.Status = status; user.UpdatedAt = now;
            }
            else
            {
                var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffCode == code, ct);
                if (staff is null) return false;
                RejectPendingDeactivation(staff.Status, status);
                if (status != "active" && staff.Position == "Administrator" && staff.Status == "active"
                    && !await _staffRepository.ExistsAsync(s => s.StaffId != staff.StaffId && s.Position == "Administrator" && s.Status == "active", ct))
                    throw new RequestValidationException("The last active Administrator cannot be deactivated.");
                if (status == "active" && staff.EmailVerifiedAt is null)
                    throw new RequestValidationException("Activate this account through email OTP and password setup first.");
                staff.Status = status; staff.UpdatedAt = now;
            }
            if (status != "active") await RevokeAsync(detail.Id, type, now, ct);
            return true;
        }, cancellationToken);
    }

    private static void RejectPendingDeactivation(string currentStatus, string requestedStatus)
    {
        if (currentStatus == "pending" && requestedStatus is "suspended" or "deleted")
            throw new RequestValidationException("An account awaiting email verification cannot be suspended or deleted.");
    }

    private async Task<bool> CanRestoreRegistrationAsync(SOS.DAL.Entities.AppUser user, CancellationToken ct)
    {
        if (user.Status is not ("suspended" or "deleted") || user.EmailVerifiedAt is not null || user.UserType != AuthConstants.CustomerUserType
            || user.GoogleSub is not null || user.SuspensionIsPermanent || user.SuspendedUntil is not null)
            return false;

        // The old suspension or deletion updated the account and revoked the outstanding OTP in one transaction.
        // PostgreSQL maintains updated_at itself, so the row transactions provide the evidence.
        return await tokens.WasRegistrationChallengeRevokedWithAccountUpdateAsync(
            user.AppUserId, AuthConstants.EmailVerificationPurpose, ct);
    }

    private async Task EnsureUniqueAsync(string type, string email, string? phone, Guid exceptId, CancellationToken ct)
    {
        var duplicate = type == "user"
            ? await _userRepository.ExistsAsync(u => u.AppUserId != exceptId && (u.Email.ToLower() == email || (phone != null && u.PhoneNumber == phone)), ct)
            : await _staffRepository.ExistsAsync(s => s.StaffId != exceptId && (s.Email.ToLower() == email || (phone != null && s.PhoneNumber == phone)), ct);
        var otherDomainEmail = type == "user"
            ? await _staffRepository.ExistsAsync(s => s.Email.ToLower() == email, ct)
            : await _userRepository.ExistsAsync(u => u.Email.ToLower() == email, ct);
        if (duplicate || otherDomainEmail) throw new ConflictException("Email or phone number is already registered.");
    }
    private static string? NormalizePhone(string? phone) => string.IsNullOrWhiteSpace(phone) ? null : phone.Replace(" ", "");
    private async Task RevokeAsync(Guid id, string type, DateTime now, CancellationToken ct)
    {
        await devices.RevokeAllAsync(id, type == "staff", now, ct);
        foreach (var purpose in new[] { "otp", "password_reset", "email_verification" })
            await tokens.InvalidateAsync(id, type == "staff", purpose, now, ct);
    }
    private async Task<T> WriteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        try { return await unitOfWork.ExecuteAsync(key, operation, ct); }
        catch (PersistenceConflictException) { throw new ConflictException("Account data conflicts with an existing record. Please refresh and try again."); }
    }

    public async Task<AccountDetailResponse> CreateAccountAsync(CreateAccountRequest request, CancellationToken cancellationToken = default)
    {
        createValidator.ValidateAndThrow(request);
        request.AccountType = AccountRules.Type(request.AccountType);
        request.Email = request.Email.Trim().ToLowerInvariant();
        request.PhoneNumber = NormalizePhone(request.PhoneNumber)!;
        request.FullName = request.FullName.Trim();
        return await WriteAsync($"auth:registration:{request.Email}", async ct =>
        {
            await EnsureUniqueAsync(request.AccountType, request.Email, request.PhoneNumber, Guid.Empty, ct);
            var now = time.GetUtcNow().UtcDateTime;
            var hashedPassword = _passwordHasher.Hash(request.Password);

            if (request.AccountType.Equals("User", StringComparison.OrdinalIgnoreCase))
            {
                var newUser = new SOS.DAL.Entities.AppUser
                {
                    AppUserId = Guid.NewGuid(),
                    Email = request.Email,
                    PhoneNumber = request.PhoneNumber,
                    FullName = request.FullName,
                    PasswordHash = hashedPassword,
                    UserType = request.Role,
                    CredibilityScore = 100,
                    Status = "pending",
                    ConnectionCode = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
                    CreatedAt = now,
                    UpdatedAt = now,
                    ContentTemplate = "I am in danger. Please help me!",
                    CountdownSeconds = 5,
                    AutoRecordEvidence = false,
                    NotifyContacts = true,
                    NotifySafetyCircle = false,
                    UseContactSettings = true,
                    SosSettingsUpdatedAt = now,
                    EmailVerifiedAt = null
                };

                await _userRepository.AddAsync(newUser, ct);

                return new AccountDetailResponse
                {
                    Id = newUser.AppUserId,
                    Code = newUser.ConnectionCode,
                    FullName = newUser.FullName,
                    Email = newUser.Email,
                    PhoneNumber = newUser.PhoneNumber,
                    Role = newUser.UserType,
                    Status = newUser.Status,
                    AccountType = "User",
                    JoinedAt = newUser.CreatedAt
                };
            }
            else if (request.AccountType.Equals("Staff", StringComparison.OrdinalIgnoreCase))
            {
                var newStaff = new SOS.DAL.Entities.Staff
                {
                    StaffId = Guid.NewGuid(),
                    Email = request.Email,
                    PhoneNumber = request.PhoneNumber,
                    FullName = request.FullName,
                    PasswordHash = hashedPassword,
                    Position = request.Role,
                    Status = "pending",
                    StaffCode = "STF-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                    CreatedAt = now,
                    UpdatedAt = now,
                    EmailVerifiedAt = null,
                    MustChangePassword = true
                };

                await _staffRepository.AddAsync(newStaff, ct);

                return new AccountDetailResponse
                {
                    Id = newStaff.StaffId,
                    Code = newStaff.StaffCode,
                    FullName = newStaff.FullName,
                    Email = newStaff.Email,
                    PhoneNumber = newStaff.PhoneNumber,
                    Role = newStaff.Position,
                    Status = newStaff.Status,
                    AccountType = "Staff",
                    JoinedAt = newStaff.CreatedAt
                };
            }

            throw new RequestValidationException("Invalid account type.");
        }, cancellationToken);
    }
}
