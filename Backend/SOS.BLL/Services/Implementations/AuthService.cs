using SOS.BLL.Policies.Credibility;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class AuthService(
    IUserRepository users, IStaffRepository staffs, IAuthTokenRepository tokens,
    IPasswordHasher passwords, IAccessTokenProvider accessTokens, TimeProvider time,
    IMemoryCache cache, IEmailSender emails,
    IRequestValidator<LoginRequest> loginValidator,
    IRequestValidator<RegisterRequest> registerValidator,
    IRequestValidator<VerifyOtpRequest> otpValidator,
    IRequestValidator<ChangePasswordRequest> changeValidator,
    IRequestValidator<ResetPasswordRequest> resetValidator,
    ILoginDeviceRepository devices, IAuthUnitOfWork unitOfWork, IVerificationTokenHasher hashes,
    ILogger<AuthService>? logger = null, IGoogleIdentityVerifier? googleIdentity = null,
    INotificationRepository? notifications = null, INotificationRealtimePublisher? notificationRealtime = null) : IAuthService
{
    private DateTime Now => time.GetUtcNow().UtcDateTime;
    private static string OwnerKey(Guid id) => $"auth:owner:{id:N}";
    private static string RegistrationKey(string email) => $"auth:registration:{email}";
    private static string GenerateOtp() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

    public async Task<LoginResponse> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default)
    {
        new GoogleLoginRequestValidator().ValidateAndThrow(request);
        if (googleIdentity is null) throw new InvalidOperationException("Google sign-in is not configured.");
        GoogleIdentity identity;
        try { identity = await googleIdentity.VerifyAsync(request.IdToken, cancellationToken); }
        catch (Google.Apis.Auth.InvalidJwtException) { throw new AuthenticationFailedException(); }
        if (!identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Subject)) throw new AuthenticationFailedException();
        var email = NormalizeEmail(identity.Email);
        var type = NormalizeLoginType(request.LoginType);
        LimitAttempts($"GOOGLE_{identity.Subject}", 10, TimeSpan.FromMinutes(1));
        if (type == AuthConstants.StaffLoginType)
            return await GoogleStaffLoginAsync(request, identity, email, cancellationToken);
        if (await staffs.ExistsAsync(s => s.GoogleSub == identity.Subject || s.Email.ToLower() == email, cancellationToken))
            throw new LoginAccessDeniedException();
        var discovered = await users.FirstOrDefaultAsync(u => u.GoogleSub == identity.Subject, cancellationToken)
            ?? await users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, cancellationToken);
        var lockKey = discovered is null ? RegistrationKey(email) : OwnerKey(discovered.AppUserId);
        return await unitOfWork.ExecuteAsync($"auth:email-write|{lockKey}", async ct =>
        {
            if (await staffs.ExistsAsync(s => s.GoogleSub == identity.Subject || s.Email.ToLower() == email, ct))
                throw new LoginAccessDeniedException();
            var user = await users.FirstOrDefaultAsync(u => u.GoogleSub == identity.Subject, ct);
            if (user is null)
            {
                user = await users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
                if (user is not null)
                {
                    EnsureEnabled(user);
                    if (!string.IsNullOrEmpty(user.GoogleSub))
                        throw new ConflictException("This account is already linked to another Google identity.");
                    // Google cannot guarantee current ownership of third-party email addresses.
                    if (!identity.AuthoritativeEmail && (string.IsNullOrEmpty(request.ExistingPassword)
                        || string.IsNullOrEmpty(user.PasswordHash) || !passwords.Verify(request.ExistingPassword, user.PasswordHash)))
                        throw new ConflictException("Enter your existing app password in the password field, then select Google again to link this email securely.");
                    user.GoogleSub = identity.Subject;
                    user.EmailVerifiedAt ??= Now;
                    user.UpdatedAt = Now;
                }
                else
                {
                    if (await staffs.ExistsAsync(s => s.Email.ToLower() == email, ct))
                        throw new LoginAccessDeniedException();
                    var name = string.IsNullOrWhiteSpace(identity.Name) ? email : identity.Name.Trim();
                    user = AuthMappings.ToNewCustomer(name[..Math.Min(name.Length, RegisterRequestValidator.FullNameMaxLength)], email, null, null, Now);
                    user.GoogleSub = identity.Subject;
                    await users.AddAsync(user, ct);
                }
            }
            EnsureEnabled(user);
            var device = new LoginDevice
            {
                LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId,
                DeviceIdentifier = string.IsNullOrWhiteSpace(request.DeviceIdentifier) ? Guid.NewGuid().ToString("N") : request.DeviceIdentifier.Trim(),
                DeviceName = request.DeviceName?.Trim(), Platform = request.Platform,
                CreatedAt = Now, LastSeenAt = Now, ExpiresAt = Now.AddDays(90)
            };
            await devices.AddAsync(device, ct);
            return IssueToken(FromUser(user), AuthConstants.UserLoginType, device);
        }, cancellationToken);
    }

    private async Task<LoginResponse> GoogleStaffLoginAsync(GoogleLoginRequest request, GoogleIdentity identity, string email, CancellationToken cancellationToken)
    {
        var discovered = await staffs.FirstOrDefaultAsync(s => s.GoogleSub == identity.Subject, cancellationToken)
            ?? await staffs.FirstOrDefaultAsync(s => s.Email.ToLower() == email, cancellationToken);
        if (discovered is null)
        {
            if (await users.ExistsAsync(u => u.GoogleSub == identity.Subject || u.Email.ToLower() == email, cancellationToken))
                throw new LoginAccessDeniedException();
            throw new AuthenticationFailedException();
        }
        return await unitOfWork.ExecuteAsync(OwnerKey(discovered.StaffId), async ct =>
        {
            var staff = await staffs.FirstOrDefaultAsync(s => s.GoogleSub == identity.Subject, ct)
                ?? await staffs.FirstOrDefaultAsync(s => s.Email.ToLower() == email, ct)
                ?? throw new AuthenticationFailedException();
            EnsureEnabled(staff.Status);
            if (string.IsNullOrEmpty(staff.GoogleSub))
            {
                if (!identity.AuthoritativeEmail && (string.IsNullOrEmpty(request.ExistingPassword)
                    || string.IsNullOrEmpty(staff.PasswordHash) || !passwords.Verify(request.ExistingPassword, staff.PasswordHash)))
                    throw new ConflictException("Enter your existing app password in the password field, then select Google again to link this email securely.");
                staff.GoogleSub = identity.Subject;
                staff.EmailVerifiedAt ??= Now;
                staff.UpdatedAt = Now;
            }
            else if (staff.GoogleSub != identity.Subject)
                throw new ConflictException("This account is already linked to another Google identity.");
            var device = new LoginDevice
            {
                LoginDeviceId = Guid.NewGuid(), StaffId = staff.StaffId,
                DeviceIdentifier = string.IsNullOrWhiteSpace(request.DeviceIdentifier) ? Guid.NewGuid().ToString("N") : request.DeviceIdentifier.Trim(),
                DeviceName = request.DeviceName?.Trim(), Platform = request.Platform,
                CreatedAt = Now, LastSeenAt = Now, ExpiresAt = Now.AddDays(90)
            };
            await devices.AddAsync(device, ct);
            return IssueToken(FromStaff(staff), AuthConstants.StaffLoginType, device);
        }, cancellationToken);
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        loginValidator.ValidateAndThrow(request);
        var type = NormalizeLoginType(request.LoginType);
        var email = NormalizeEmail(request.Username);
        LimitAttempts($"LOGIN_{type}_{email}", 10, TimeSpan.FromMinutes(1));
        var owner = await FindOwnerAsync(email, type, cancellationToken) ?? throw new AuthenticationFailedException();
        return await unitOfWork.ExecuteAsync(OwnerKey(owner.Id), async ct =>
        {
            var current = await FindOwnerAsync(email, type, ct) ?? throw new AuthenticationFailedException();
            if (!passwords.Verify(request.Password, current.PasswordHash)) throw new AuthenticationFailedException();
            EnsureEnabled(current);
            var now = Now;
            var device = new LoginDevice
            {
                LoginDeviceId = Guid.NewGuid(), AppUserId = type == AuthConstants.UserLoginType ? current.Id : null,
                StaffId = type == AuthConstants.StaffLoginType ? current.Id : null,
                DeviceIdentifier = string.IsNullOrWhiteSpace(request.DeviceIdentifier) ? Guid.NewGuid().ToString("N") : request.DeviceIdentifier.Trim(),
                DeviceName = request.DeviceName?.Trim(), Platform = request.Platform.Trim().ToLowerInvariant(),
                CreatedAt = now, LastSeenAt = now, ExpiresAt = now.AddDays(90)
            };
            await devices.AddAsync(device, ct);
            return IssueToken(current, type, device);
        }, cancellationToken);
    }

    public async Task ChangePasswordAsync(Guid userId, string loginType, ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        changeValidator.ValidateAndThrow(request);
        var type = NormalizeLoginType(loginType);
        var attemptKey = $"CHANGE_{type}_{userId}";
        CheckPasswordLock(attemptKey);
        Notification? passwordNotice = null;
        string? changedEmail = null;
        string? noticeContent = null;
        await unitOfWork.ExecuteAsync(OwnerKey(userId), async ct =>
        {
            CheckPasswordLock(attemptKey);
            var owner = await FindOwnerByIdAsync(userId, type, ct) ?? throw new KeyNotFoundException("Account not found.");
            EnsureEnabled(owner);
            var hasPassword = !string.IsNullOrEmpty(owner.PasswordHash);
            if (!hasPassword && string.IsNullOrEmpty(owner.GoogleSub))
                throw new RequestValidationException("This account cannot set a password through this flow.");
            if (hasPassword && (string.IsNullOrEmpty(request.OldPassword) || !passwords.Verify(request.OldPassword, owner.PasswordHash)))
            {
                RecordPasswordFailure(attemptKey);
                throw new RequestValidationException("The current password is invalid.");
            }
            await SetPasswordAsync(owner, type, request.NewPassword, ct);
            var changedAt = Now;
            changedEmail = owner.Email;
            var localTime = new DateTimeOffset(DateTime.SpecifyKind(changedAt, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(7));
            noticeContent = $"Your password was changed on {localTime:dd/MM/yyyy HH:mm:ss} (UTC+07:00). " +
                "If you did not make this change, reset your password immediately and contact support.";
            if (notifications is not null)
            {
                passwordNotice = new Notification
                {
                    NotificationId = Guid.CreateVersion7(), NotificationType = NotificationConstants.PasswordChangedType,
                    Title = "Password changed", Content = noticeContent, CreatedAt = changedAt, SentAt = changedAt,
                    LifecycleStatus = "sent",
                    NotificationRecipients = [new NotificationRecipient
                    {
                        RecipientId = Guid.CreateVersion7(), AppUserId = type == AuthConstants.UserLoginType ? userId : null,
                        StaffId = type == AuthConstants.StaffLoginType ? userId : null, DeliveryStatus = "pending"
                    }]
                };
                // Commit the inbox notice with the password change and session revocation.
                await notifications.AddAsync(passwordNotice, ct);
            }
            return true;
        }, cancellationToken);
        cache.Remove(attemptKey);
        // The password is already committed. Delivery failure must not report a failed password change.
        if (passwordNotice is not null && notificationRealtime is not null)
        {
            try
            {
                if (type == AuthConstants.StaffLoginType)
                    await notificationRealtime.PublishToStaffAsync(userId, passwordNotice.ToQueuedResponse(), cancellationToken);
                else
                    await notificationRealtime.PublishToUserAsync(userId, passwordNotice.ToQueuedResponse(), cancellationToken);
            }
            catch (Exception exception) { logger?.LogWarning(exception, "Password change notice was saved but realtime delivery failed."); }
        }
        try { await emails.SendEmailAsync(changedEmail!, "SOS SAFETY - Password changed", noticeContent!, cancellationToken); }
        catch (Exception exception) { logger?.LogWarning(exception, "Password changed successfully but its confirmation email could not be delivered."); }
    }

    public async Task<LogoutResponse> LogoutAsync(Guid userId, string loginType, Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var type = NormalizeLoginType(loginType);
        await unitOfWork.ExecuteAsync(OwnerKey(userId), async ct =>
        {
            var device = await devices.FirstOrDefaultAsync(d => d.LoginDeviceId == sessionId, ct);
            if (device is null || !BelongsTo(device, userId, type)) throw new InvalidAuthTokenException();
            device.RevokedAt ??= Now;
            device.PushToken = null;
            device.PushTokenUpdatedAt = null;
            return true;
        }, cancellationToken);
        return new LogoutResponse { Success = true, Message = "Logout successful." };
    }

    // Only called with a session claim from an already validated JWT.
    public async Task<bool> IsAccessTokenActiveAsync(Guid userId, string loginType, Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || sessionId == Guid.Empty) return false;
        string type;
        try { type = NormalizeLoginType(loginType); }
        catch (RequestValidationException) { return false; }
        var device = await devices.FirstOrDefaultAsync(d => d.LoginDeviceId == sessionId, cancellationToken);
        if (device is null || !BelongsTo(device, userId, type) || device.RevokedAt != null || device.ExpiresAt <= Now) return false;
        var owner = await FindOwnerByIdAsync(userId, type, cancellationToken);
        return owner?.User is { } user
            ? AccountSuspensionState.IsActive(user, Now) && !AccountSuspensionState.InvalidatesSession(user, device.CreatedAt, Now)
            : owner is not null && string.Equals(owner.Status, AuthConstants.ActiveStatus, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<RegistrationChallengeResponse> InitiateRegistrationAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        registerValidator.ValidateAndThrow(request);
        var email = NormalizeEmail(request.Email);
        var phone = request.Phone.Replace(" ", string.Empty).Trim();
        // The persisted challenge enforces cooldown inside the registration lock.
        // A rejected request must not reserve a new in-memory send window.
        var otp = GenerateOtp();
        var challengeId = await unitOfWork.ExecuteAsync(RegistrationKey(email), async ct =>
        {
            if (await staffs.ExistsAsync(s => s.Email.ToLower() == email, ct))
                throw new ConflictException("Email is already registered.");
            var user = await users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
            if (user is not null)
            {
                if (user.GoogleSub is not null && user.PasswordHash is null)
                    throw new ConflictException("This email is linked to a Google account. Please sign in with Google and add a password using Change Password in Profile.");
                if (user.Status != AuthConstants.PendingStatus || user.EmailVerifiedAt != null)
                    throw new ConflictException("Email is already registered.");
                // Bind the new submitted profile/password to a fresh challenge; old challenge IDs cannot activate it.
                await CheckCooldownAsync(user.AppUserId, false, AuthConstants.EmailVerificationPurpose, ct);
                if (await users.ExistsAsync(u => u.PhoneNumber == phone && u.AppUserId != user.AppUserId, ct))
                    throw new ConflictException("Phone number is already registered.");
                user.FullName = request.FullName.Trim();
                user.PhoneNumber = phone;
                user.PasswordHash = passwords.Hash(request.Password);
                user.UpdatedAt = Now;
            }
            else
            {
                if (await users.ExistsAsync(u => u.PhoneNumber == phone, ct))
                    throw new ConflictException("Phone number is already registered.");
                user = AuthMappings.ToNewCustomer(request.FullName.Trim(), email, phone, passwords.Hash(request.Password), Now);
                user.Status = AuthConstants.PendingStatus;
                user.EmailVerifiedAt = null;
                await users.AddAsync(user, ct);
            }
            return await StoreOtpAsync(user.AppUserId, false, AuthConstants.EmailVerificationPurpose, otp, ct);
        }, cancellationToken);
        await SendRegistrationOtpAsync(email, otp, cancellationToken);
        return new RegistrationChallengeResponse(challengeId);
    }

    public async Task<RegistrationChallengeResponse> ResendRegistrationOtpAsync(ResendRegistrationOtpRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ChallengeId == Guid.Empty) throw new RequestValidationException("Please register again to obtain a verification challenge.");
        var email = NormalizeEmail(request.Email);
        var otp = GenerateOtp();
        var challengeId = await unitOfWork.ExecuteAsync(RegistrationKey(email), async ct =>
        {
            var user = await users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
            if (user is null || user.Status != AuthConstants.PendingStatus || user.EmailVerifiedAt != null)
                throw new RequestValidationException("No pending registration found. Please register again.");
            var previous = await tokens.FindLatestAsync(user.AppUserId, false, AuthConstants.EmailVerificationPurpose, ct);
            if (previous?.TokenId != request.ChallengeId)
                throw new RequestValidationException("Registration changed. Please register again.");
            await CheckCooldownAsync(user.AppUserId, false, AuthConstants.EmailVerificationPurpose, ct);
            // Keep the challenge bound to this submitted profile across resends, including lost responses.
            // Re-registering still creates a fresh ID, so an older profile cannot be activated.
            previous!.TokenHash = hashes.HashOtp(previous.TokenId, previous.Purpose, otp);
            previous.CreatedAt = Now;
            previous.ExpiresAt = Now.AddMinutes(5);
            previous.UsedAt = null;
            previous.AttemptCount = 0;
            return previous.TokenId;
        }, cancellationToken);
        await SendRegistrationOtpAsync(email, otp, cancellationToken);
        return new RegistrationChallengeResponse(challengeId);
    }

    public async Task VerifyRegistrationOtpAsync(VerifyOtpRequest request, CancellationToken cancellationToken = default)
    {
        otpValidator.ValidateAndThrow(request);
        if (request.ChallengeId == Guid.Empty) throw new RequestValidationException("Please register again to obtain a verification challenge.");
        var email = NormalizeEmail(request.Email);
        var valid = await unitOfWork.ExecuteAsync(RegistrationKey(email), async ct =>
        {
            var user = await users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
            if (user is null || user.Status != AuthConstants.PendingStatus || user.EmailVerifiedAt != null)
                throw new RequestValidationException("OTP expired or invalid email.");
            if (!await ConsumeOtpAsync(user.AppUserId, false, AuthConstants.EmailVerificationPurpose, request.Otp, ct, request.ChallengeId)) return false;
            user.EmailVerifiedAt = Now;
            user.Status = AuthConstants.ActiveStatus;
            user.UpdatedAt = Now;
            return true;
        }, cancellationToken);
        // Commit failed guesses before returning validation errors.
        if (!valid) throw new RequestValidationException("Invalid OTP or too many invalid attempts.");
    }

    public async Task InitiateForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var type = NormalizeLoginType(request.LoginType);
        var email = NormalizeEmail(request.Email);
        // Check before account lookup so a missing SMTP configuration cannot be
        // used to distinguish registered from unknown email addresses.
        if (emails is IEmailSenderReadiness { IsConfigured: false })
            throw new PasswordResetEmailUnavailableException();
        ReserveResetSend($"RESET_SEND_{type}_{email}");
        var owner = await FindOwnerAsync(email, type, cancellationToken);
        if (owner is null || !CanReset(owner)) return;
        var otp = GenerateOtp();
        var shouldSend = await unitOfWork.ExecuteAsync(OwnerKey(owner.Id), async ct =>
        {
            var current = await FindOwnerAsync(email, type, ct);
            if (current is null || !CanReset(current)) return false;
            // Persistent cooldown must not expose account existence after an API restart.
            var latest = await tokens.FindLatestAsync(current.Id, type == AuthConstants.StaffLoginType, AuthConstants.OtpPurpose, ct);
            if (latest is not null && latest.CreatedAt.AddSeconds(60) > Now) return false;
            await tokens.InvalidateAsync(current.Id, type == AuthConstants.StaffLoginType, AuthConstants.PasswordResetPurpose, Now, ct);
            await StoreOtpAsync(current.Id, type == AuthConstants.StaffLoginType, AuthConstants.OtpPurpose, otp, ct);
            return true;
        }, cancellationToken);
        if (!shouldSend) return;
        try { await SendOtpAsync(email, otp, true, cancellationToken); }
        catch (InvalidOperationException)
        {
            // Preserve the public response for existing and unknown emails, including SMTP failures.
            logger?.LogWarning("Password reset email delivery failed; the caller can retry after cooldown.");
        }
    }

    public async Task<string> VerifyForgotPasswordOtpAsync(VerifyForgotPasswordOtpRequest request, CancellationToken cancellationToken = default)
    {
        var type = NormalizeLoginType(request.LoginType);
        var email = NormalizeEmail(request.Email);
        otpValidator.ValidateAndThrow(new VerifyOtpRequest { Email = email, Otp = request.Otp });
        var owner = await FindOwnerAsync(email, type, cancellationToken) ?? throw new RequestValidationException("OTP expired or invalid email.");
        var resetToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var valid = await unitOfWork.ExecuteAsync(OwnerKey(owner.Id), async ct =>
        {
            var current = await FindOwnerAsync(email, type, ct) ?? throw new InvalidAuthTokenException();
            if (!CanReset(current)) throw new InvalidAuthTokenException();
            var isStaff = type == AuthConstants.StaffLoginType;
            if (!await ConsumeOtpAsync(current.Id, isStaff, AuthConstants.OtpPurpose, request.Otp, ct)) return false;
            await tokens.InvalidateAsync(current.Id, isStaff, AuthConstants.PasswordResetPurpose, Now, ct);
            await tokens.AddAsync(NewToken(current.Id, isStaff, AuthConstants.PasswordResetPurpose,
                hashes.HashRandomToken(resetToken), TimeSpan.FromMinutes(15)), ct);
            return true;
        }, cancellationToken);
        if (!valid) throw new RequestValidationException("Invalid OTP or too many invalid attempts.");
        return resetToken;
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        resetValidator.ValidateAndThrow(request);
        var type = NormalizeLoginType(request.LoginType);
        var email = NormalizeEmail(request.Email);
        var owner = await FindOwnerAsync(email, type, cancellationToken) ?? throw new ExpiredPasswordResetException();
        var hash = hashes.HashRandomToken(request.ResetToken);
        await unitOfWork.ExecuteAsync(OwnerKey(owner.Id), async ct =>
        {
            var current = await FindOwnerAsync(email, type, ct) ?? throw new InvalidAuthTokenException();
            if (!CanReset(current)) throw new InvalidAuthTokenException();
            var token = await tokens.FirstOrDefaultAsync(t => t.TokenHash == hash && t.Purpose == AuthConstants.PasswordResetPurpose, ct);
            if (token is null || token.UsedAt != null || token.ExpiresAt <= Now
                || (type == AuthConstants.UserLoginType ? token.AppUserId != current.Id : token.StaffId != current.Id))
                throw new ExpiredPasswordResetException();
            token.UsedAt = Now;
            await SetPasswordAsync(current, type, request.NewPassword, ct);
            if (current.User is not null)
            {
                current.User.EmailVerifiedAt = Now;
                current.User.Status = "active";
            }
            else
            {
                var staff = await staffs.FirstOrDefaultAsync(s => s.StaffId == current.Id, ct) ?? throw new InvalidAuthTokenException();
                staff.EmailVerifiedAt = Now;
                staff.Status = "active";
            }
            return true;
        }, cancellationToken);
        cache.Remove($"RESET_SEND_{type}_{email}");
        cache.Remove($"CHANGE_{type}_{owner.Id}");
    }

    public async Task<LoginResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) throw new InvalidAuthTokenException();
        var hash = hashes.HashRandomToken(request.RefreshToken);
        var candidate = await devices.FindByRefreshHashAsync(hash, cancellationToken) ?? throw new InvalidAuthTokenException();
        var ownerId = candidate.AppUserId ?? candidate.StaffId ?? throw new InvalidAuthTokenException();
        return await unitOfWork.ExecuteAsync(OwnerKey(ownerId), async ct =>
        {
            var device = await devices.FirstOrDefaultAsync(d => d.RefreshTokenHash == hash, ct);
            if (device is null || device.RevokedAt != null || device.ExpiresAt <= Now) throw new InvalidAuthTokenException();
            var type = device.AppUserId != null ? AuthConstants.UserLoginType : AuthConstants.StaffLoginType;
            var owner = await FindOwnerByIdAsync(ownerId, type, ct) ?? throw new InvalidAuthTokenException();
            EnsureEnabled(owner);
            if (owner.User is { } user && AccountSuspensionState.InvalidatesSession(user, device.CreatedAt, Now))
                throw new InvalidAuthTokenException();
            return IssueToken(owner, type, device);
        }, cancellationToken);
    }

    private LoginResponse IssueToken(AccountOwner owner, string type, LoginDevice device)
    {
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        device.RefreshTokenHash = hashes.HashRandomToken(refreshToken);
        device.LastSeenAt = Now;
        // Rotation preserves the absolute 90-day session expiry.
        var access = accessTokens.Create(owner.Id, owner.Role, type, owner.Email, device.LoginDeviceId);
        return AuthMappings.ToLoginResponse(owner.Id, owner.Role, type, owner.Email, owner.FullName,
            access.Value, access.ExpiresAt, refreshToken, owner.User);
    }

    private async Task SetPasswordAsync(AccountOwner owner, string type, string password, CancellationToken ct)
    {
        var hash = passwords.Hash(password);
        if (owner.User is not null) { owner.User.PasswordHash = hash; owner.User.UpdatedAt = Now; }
        else
        {
            var staff = await staffs.FirstOrDefaultAsync(s => s.StaffId == owner.Id, ct) ?? throw new InvalidAuthTokenException();
            staff.PasswordHash = hash; staff.MustChangePassword = false; staff.UpdatedAt = Now;
        }
        await devices.RevokeAllAsync(owner.Id, type == AuthConstants.StaffLoginType, Now, ct);
        await tokens.InvalidateAsync(owner.Id, type == AuthConstants.StaffLoginType, AuthConstants.EmailVerificationPurpose, Now, ct);
        await tokens.InvalidateAsync(owner.Id, type == AuthConstants.StaffLoginType, AuthConstants.OtpPurpose, Now, ct);
        await tokens.InvalidateAsync(owner.Id, type == AuthConstants.StaffLoginType, AuthConstants.PasswordResetPurpose, Now, ct);
    }

    private async Task<Guid> StoreOtpAsync(Guid ownerId, bool isStaff, string purpose, string otp, CancellationToken ct)
    {
        await tokens.InvalidateAsync(ownerId, isStaff, purpose, Now, ct);
        var token = NewToken(ownerId, isStaff, purpose, string.Empty, TimeSpan.FromMinutes(5));
        token.TokenHash = hashes.HashOtp(token.TokenId, purpose, otp);
        await tokens.AddAsync(token, ct);
        return token.TokenId;
    }

    private AuthToken NewToken(Guid ownerId, bool isStaff, string purpose, string hash, TimeSpan lifetime) => new()
    {
        TokenId = Guid.NewGuid(), AppUserId = isStaff ? null : ownerId, StaffId = isStaff ? ownerId : null,
        Purpose = purpose, TokenHash = hash, CreatedAt = Now, ExpiresAt = Now.Add(lifetime)
    };

    private async Task<bool> ConsumeOtpAsync(Guid ownerId, bool isStaff, string purpose, string otp, CancellationToken ct, Guid? challengeId = null)
    {
        var token = await tokens.FindLatestAsync(ownerId, isStaff, purpose, ct);
        if (token is null || (challengeId != null && token.TokenId != challengeId)
            || token.UsedAt != null || token.ExpiresAt <= Now || token.AttemptCount >= 5)
            throw new RequestValidationException("OTP expired or invalid email.");
        token.AttemptCount++;
        if (!hashes.VerifyOtp(token.TokenId, purpose, otp, token.TokenHash))
        {
            if (token.AttemptCount >= 5) token.UsedAt = Now;
            return false;
        }
        token.UsedAt = Now;
        return true;
    }

    private async Task CheckCooldownAsync(Guid ownerId, bool isStaff, string purpose, CancellationToken ct)
    {
        var latest = await tokens.FindLatestAsync(ownerId, isStaff, purpose, ct);
        if (latest is not null && latest.CreatedAt.AddSeconds(60) > Now)
            throw new AuthRateLimitException(Math.Max(1, (int)Math.Ceiling((latest.CreatedAt.AddSeconds(60) - Now).TotalSeconds)));
    }

    private async Task SendRegistrationOtpAsync(string email, string otp, CancellationToken ct)
    {
        try { await SendOtpAsync(email, otp, false, ct); }
        catch (InvalidOperationException exception)
        {
            // The pending account/challenge was committed before delivery. Keep it
            // pending and retain the cooldown; delivery failure is not activation.
            throw new RegistrationEmailUnavailableException(exception);
        }
    }

    private Task SendOtpAsync(string email, string otp, bool reset, CancellationToken ct) => emails.SendEmailAsync(email,
        reset ? "SOS SAFETY - Password Reset Verification Code" : "SOS SAFETY - Verification Code",
        $"Your verification code is: {otp}. It will expire in 5 minutes.", ct);

    private static bool CanReset(AccountOwner owner) => owner.PasswordHash is not null
        && (string.Equals(owner.Status, "active", StringComparison.OrdinalIgnoreCase)
            || string.Equals(owner.Status, "pending", StringComparison.OrdinalIgnoreCase));

    private sealed record AccountOwner(Guid Id, string Email, string FullName, string Role, string Status, string? PasswordHash, AppUser? User, string? GoogleSub);

    private async Task<AccountOwner?> FindOwnerAsync(string email, string type, CancellationToken ct)
    {
        if (type == AuthConstants.UserLoginType)
        {
            var user = await users.FirstOrDefaultAsync(u => u.Email.ToLower() == email, ct);
            return user is null ? null : FromUser(user);
        }
        var staff = await staffs.FirstOrDefaultAsync(s => s.Email.ToLower() == email, ct);
        return staff is null ? null : FromStaff(staff);
    }

    private async Task<AccountOwner?> FindOwnerByIdAsync(Guid id, string type, CancellationToken ct)
    {
        if (type == AuthConstants.UserLoginType)
        {
            var user = await users.FirstOrDefaultAsync(u => u.AppUserId == id, ct);
            return user is null ? null : FromUser(user);
        }
        var staff = await staffs.FirstOrDefaultAsync(s => s.StaffId == id, ct);
        return staff is null ? null : FromStaff(staff);
    }

    private static AccountOwner FromUser(AppUser user) => new(user.AppUserId, user.Email, user.FullName,
        user.UserType, user.Status, user.PasswordHash, user, user.GoogleSub);
    private static AccountOwner FromStaff(Staff staff) => new(staff.StaffId, staff.Email, staff.FullName,
        staff.Position, staff.Status, staff.PasswordHash, null, staff.GoogleSub);
    private static bool BelongsTo(LoginDevice device, Guid ownerId, string type) =>
        type == AuthConstants.UserLoginType ? device.AppUserId == ownerId : device.StaffId == ownerId;
    private static string NormalizeEmail(string email)
    {
        var value = email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (value.Length > 254 || !new EmailAddressAttribute().IsValid(value)) throw new RequestValidationException("Email is not valid.");
        return value;
    }
    private static string NormalizeLoginType(string loginType)
    {
        if (string.Equals(loginType, "USER", StringComparison.OrdinalIgnoreCase)) return "USER";
        if (string.Equals(loginType, "STAFF", StringComparison.OrdinalIgnoreCase)) return "STAFF";
        throw new RequestValidationException("Unsupported login type.");
    }
    private static void EnsureEnabled(string status)
    {
        if (!string.Equals(status, AuthConstants.ActiveStatus, StringComparison.OrdinalIgnoreCase)) throw new AccountDisabledException();
    }

    private void EnsureEnabled(AppUser user)
    {
        var now = Now;
        if (!AccountSuspensionState.IsActive(user, now))
        {
            var suspension = AccountSuspensionWindow.Read(user) is { } window && window.IsEffective(now) ? window : null;
            if (suspension?.Until is { } end)
                throw new AccountDisabledException($"Access is suspended due to an account penalty until {end:u} (UTC).");
            if (suspension is not null && user.SuspensionIsPermanent)
                throw new AccountDisabledException("Access is suspended indefinitely due to an account penalty.");
            throw new AccountDisabledException();
        }
        if (string.Equals(user.Status, "suspended", StringComparison.OrdinalIgnoreCase))
        {
            user.Status = AuthConstants.ActiveStatus;
            user.UpdatedAt = now;
        }
    }

    private void EnsureEnabled(AccountOwner owner)
    {
        if (owner.User is not null)
        {
            EnsureEnabled(owner.User);
            return;
        }

        EnsureEnabled(owner.Status);
    }

    // Shared across Web/Mobile within this API instance. Use distributed storage before scaling out.
    private sealed class PasswordAttemptState
    {
        public int Count { get; set; }
        public DateTimeOffset? LockedUntil { get; set; }
        public DateTimeOffset? LastSend { get; set; }
    }
    private void CheckPasswordLock(string key)
    {
        lock (cache)
        {
            if (!cache.TryGetValue(key, out PasswordAttemptState? state) || state is null) return;
            if (state.LockedUntil is { } deadline)
            {
                if (deadline > time.GetUtcNow()) throw new AuthRateLimitException((int)Math.Ceiling((deadline - time.GetUtcNow()).TotalSeconds));
                cache.Remove(key);
            }
        }
    }
    private void RecordPasswordFailure(string key)
    {
        lock (cache)
        {
            var state = cache.Get<PasswordAttemptState>(key) ?? new PasswordAttemptState();
            if (++state.Count >= 5) state.LockedUntil = time.GetUtcNow().AddMinutes(5);
            cache.Set(key, state); // Failed guesses accumulate until success or the lock expires.
            CheckPasswordLock(key);
        }
    }
    private void ReserveResetSend(string key)
    {
        lock (cache)
        {
            CheckPasswordLock(key);
            var state = cache.Get<PasswordAttemptState>(key) ?? new PasswordAttemptState();
            var now = time.GetUtcNow();
            if (state.LastSend is { } last && last.AddSeconds(60) > now)
                throw new AuthRateLimitException((int)Math.Ceiling((last.AddSeconds(60) - now).TotalSeconds));
            state.Count++;
            state.LastSend = now;
            if (state.Count >= 5) state.LockedUntil = now.AddMinutes(10);
            cache.Set(key, state);
            // The fifth OTP remains usable: this lock applies only to sending additional codes.
        }
    }

    private sealed class AttemptWindow
    {
        public DateTimeOffset ExpiresAt { get; init; }
        public int Count { get; set; }
    }
    private void LimitAttempts(string key, int limit, TimeSpan duration)
    {
        lock (cache)
        {
            var now = time.GetUtcNow();
            if (!cache.TryGetValue(key, out AttemptWindow? window) || window is null || window.ExpiresAt <= now)
            {
                window = new AttemptWindow { ExpiresAt = now.Add(duration) };
                cache.Set(key, window, duration);
            }
            if (window.Count >= limit)
                throw new AuthRateLimitException(Math.Max(1, (int)Math.Ceiling((window.ExpiresAt - now).TotalSeconds)));
            window.Count++;
        }
    }
}
