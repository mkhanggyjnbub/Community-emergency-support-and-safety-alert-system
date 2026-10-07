using System.Security.Cryptography;
using System.Text;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Validators;
using Microsoft.Extensions.Caching.Memory;

namespace SOS.BLL.Services.Implementations;

public sealed class AuthService : IAuthService
{
    private const int RegistrationOtpMaxAttempts = 5;
    private static readonly TimeSpan RegistrationOtpLifetime = TimeSpan.FromMinutes(5);

    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IAuthTokenRepository _authTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenProvider _accessTokenProvider;
    private readonly TimeProvider _timeProvider;
    private readonly IMemoryCache _memoryCache;
    private readonly IEmailSender _emailSender;
    private readonly IRequestValidator<LoginRequest> _loginValidator;
    private readonly IRequestValidator<RegisterRequest> _registerValidator;
    private readonly IRequestValidator<VerifyOtpRequest> _verifyOtpValidator;
    private readonly IRequestValidator<ChangePasswordRequest> _changePasswordValidator;
    private readonly IRequestValidator<LogoutRequest> _logoutValidator;

    public AuthService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IAuthTokenRepository authTokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenProvider accessTokenProvider,
        TimeProvider timeProvider,
        IMemoryCache memoryCache,
        IEmailSender emailSender,
        IRequestValidator<LoginRequest> loginValidator,
        IRequestValidator<RegisterRequest> registerValidator,
        IRequestValidator<VerifyOtpRequest> verifyOtpValidator,
        IRequestValidator<ChangePasswordRequest> changePasswordValidator,
        IRequestValidator<LogoutRequest> logoutValidator)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _authTokenRepository = authTokenRepository;
        _passwordHasher = passwordHasher;
        _accessTokenProvider = accessTokenProvider;
        _timeProvider = timeProvider;
        _memoryCache = memoryCache;
        _emailSender = emailSender;
        _loginValidator = loginValidator;
        _registerValidator = registerValidator;
        _verifyOtpValidator = verifyOtpValidator;
        _changePasswordValidator = changePasswordValidator;
        _logoutValidator = logoutValidator;
    }

    public async Task<LoginResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        _loginValidator.ValidateAndThrow(request);
        var loginType = NormalizeLoginType(request.LoginType);
        var username = request.Username.Trim();

        if (loginType == AuthConstants.UserLoginType)
        {
            var user = await _userRepository.FirstOrDefaultAsync(
                candidate => candidate.Email == username,
                cancellationToken);
            if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
                throw new AuthenticationFailedException();
            EnsureAccountEnabled(user.Status);

            return await IssueTokenAsync(
                user.AppUserId,
                user.UserType,
                loginType,
                user.Email,
                user.FullName,
                user,
                cancellationToken);
        }

        var staff = await _staffRepository.FirstOrDefaultAsync(
            candidate => candidate.Email == username,
            cancellationToken);
        if (staff is null || !_passwordHasher.Verify(request.Password, staff.PasswordHash))
            throw new AuthenticationFailedException();
        EnsureAccountEnabled(staff.Status);

        return await IssueTokenAsync(
            staff.StaffId,
            staff.Position,
            loginType,
            staff.Email,
            staff.FullName,
            null,
            cancellationToken);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        string loginType,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        _changePasswordValidator.ValidateAndThrow(request);

        var normalizedLoginType = NormalizeLoginType(loginType);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (normalizedLoginType == AuthConstants.UserLoginType)
        {
            var user = await _userRepository.FirstOrDefaultAsync(
                candidate => candidate.AppUserId == userId,
                cancellationToken) ?? throw new KeyNotFoundException("Account not found.");
            if (!_passwordHasher.Verify(request.OldPassword, user.PasswordHash))
                throw new AuthenticationFailedException("The current password is invalid.");

            user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
            user.UpdatedAt = now;
            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
            return;
        }

        var staff = await _staffRepository.FirstOrDefaultAsync(
            candidate => candidate.StaffId == userId,
            cancellationToken) ?? throw new KeyNotFoundException("Account not found.");
        if (!_passwordHasher.Verify(request.OldPassword, staff.PasswordHash))
            throw new AuthenticationFailedException("The current password is invalid.");

        staff.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        staff.MustChangePassword = false;
        staff.UpdatedAt = now;
        _staffRepository.Update(staff);
        await _staffRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task<LogoutResponse> LogoutAsync(
        Guid userId,
        string loginType,
        LogoutRequest request,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty) throw new InvalidAuthTokenException("Invalid token claims.");
        _logoutValidator.ValidateAndThrow(request);
        var normalizedLoginType = NormalizeLoginType(loginType);
        var authToken = await _authTokenRepository.FirstOrDefaultAsync(
            token => token.TokenHash == HashToken(request.Token),
            cancellationToken);

        var belongsToCaller = normalizedLoginType == AuthConstants.UserLoginType
            ? authToken?.AppUserId == userId
            : authToken?.StaffId == userId;
        if (authToken is null || !belongsToCaller)
            throw new InvalidAuthTokenException("Invalid access token.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (authToken.UsedAt is null && authToken.ExpiresAt >= now)
        {
            authToken.UsedAt = now;
            _authTokenRepository.Update(authToken);
            await _authTokenRepository.SaveChangesAsync(cancellationToken);
        }

        return new LogoutResponse
        {
            Success = true,
            Message = "Logout successful."
        };
    }

    public async Task<bool> IsAccessTokenActiveAsync(
        Guid userId,
        string loginType,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(token)) return false;

        string normalizedLoginType;
        try
        {
            normalizedLoginType = NormalizeLoginType(loginType);
        }
        catch (ArgumentException)
        {
            return false;
        }

        var authToken = await _authTokenRepository.FirstOrDefaultAsync(
            candidate => candidate.TokenHash == HashToken(token),
            cancellationToken);
        if (authToken is null
            || authToken.UsedAt is not null
            || authToken.ExpiresAt < _timeProvider.GetUtcNow().UtcDateTime)
        {
            return false;
        }

        return normalizedLoginType == AuthConstants.UserLoginType
            ? authToken.AppUserId == userId
            : authToken.StaffId == userId;
    }

    public async Task<string> InitiateRegistrationAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        _registerValidator.ValidateAndThrow(request);

        var email = NormalizeEmail(request.Email);
        var phone = NormalizePhone(request.Phone);
        await EnsureEmailAndPhoneAvailableAsync(email, phone, cancellationToken);

        var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

        // The password is hashed before it is cached so the plain text never sits in memory.
        _memoryCache.Set(
            RegistrationCacheKey(email),
            new RegistrationCacheData
            {
                FullName = request.FullName.Trim(),
                Email = email,
                Phone = phone,
                PasswordHash = _passwordHasher.Hash(request.Password),
                Otp = otp
            },
            RegistrationOtpLifetime);

        var subject = "SOS SAFETY - Verification Code";
        var body = $"Your verification code is: {otp}. It will expire in {RegistrationOtpLifetime.TotalMinutes:0} minutes.";
        await _emailSender.SendEmailAsync(email, subject, body, cancellationToken);

        return "OTP sent successfully.";
    }

    public async Task VerifyRegistrationOtpAsync(
        VerifyOtpRequest request,
        CancellationToken cancellationToken = default)
    {
        _verifyOtpValidator.ValidateAndThrow(request);

        var email = NormalizeEmail(request.Email);
        var cacheKey = RegistrationCacheKey(email);

        if (!_memoryCache.TryGetValue(cacheKey, out RegistrationCacheData? cachedData) || cachedData is null)
            throw new RequestValidationException("OTP expired or invalid email.");

        if (!FixedTimeEquals(cachedData.Otp, request.Otp))
        {
            // Limit guesses so a 6-digit OTP cannot be brute-forced within its lifetime.
            if (++cachedData.FailedAttempts >= RegistrationOtpMaxAttempts)
            {
                _memoryCache.Remove(cacheKey);
                throw new RequestValidationException("Too many invalid attempts. Please register again.");
            }

            throw new RequestValidationException("Invalid OTP.");
        }

        // Re-check: another account may have taken the email or phone while the OTP was pending.
        await EnsureEmailAndPhoneAvailableAsync(cachedData.Email, cachedData.Phone, cancellationToken);

        var newUser = AuthMappings.ToNewCustomer(
            cachedData.FullName,
            cachedData.Email,
            cachedData.Phone,
            cachedData.PasswordHash,
            _timeProvider.GetUtcNow().UtcDateTime);

        await _userRepository.AddAsync(newUser, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        _memoryCache.Remove(cacheKey);
    }

    public async Task InitiateForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedLoginType = NormalizeLoginType(request.LoginType);
        bool userExists = false;

        if (normalizedLoginType == AuthConstants.UserLoginType)
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken);
            userExists = user != null;
        }
        else
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.Email == request.Email, cancellationToken);
            userExists = staff != null;
        }

        if (!userExists)
        {
            // Do not throw an error to prevent email enumeration, just return.
            // Or if you prefer to throw, we can throw here. But returning silently is more secure.
            return;
        }

        var otp = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        var cacheKey = $"FORGOT_PWD_OTP_{request.Email.ToLowerInvariant()}_{normalizedLoginType}";

        _memoryCache.Set(cacheKey, otp, TimeSpan.FromMinutes(5));

        var subject = "SOS SAFETY - Password Reset Verification Code";
        var body = $"Your password reset verification code is: {otp}. It will expire in 5 minutes.";
        await _emailSender.SendEmailAsync(request.Email, subject, body, cancellationToken);
    }

    public Task<string> VerifyForgotPasswordOtpAsync(
        VerifyForgotPasswordOtpRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedLoginType = NormalizeLoginType(request.LoginType);
        var cacheKey = $"FORGOT_PWD_OTP_{request.Email.ToLowerInvariant()}_{normalizedLoginType}";

        if (!_memoryCache.TryGetValue(cacheKey, out string? cachedOtp) || string.IsNullOrEmpty(cachedOtp))
        {
            throw new ArgumentException("OTP expired or invalid email.");
        }

        if (cachedOtp != request.Otp)
        {
            throw new ArgumentException("Invalid OTP.");
        }

        // OTP valid, remove it
        _memoryCache.Remove(cacheKey);

        // Generate a temporary reset token and cache it for 15 minutes
        var resetToken = Guid.NewGuid().ToString("N");
        var resetTokenCacheKey = $"FORGOT_PWD_TOKEN_{request.Email.ToLowerInvariant()}_{normalizedLoginType}";

        _memoryCache.Set(resetTokenCacheKey, resetToken, TimeSpan.FromMinutes(15));

        return Task.FromResult(resetToken);
    }

    public async Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedLoginType = NormalizeLoginType(request.LoginType);
        var resetTokenCacheKey = $"FORGOT_PWD_TOKEN_{request.Email.ToLowerInvariant()}_{normalizedLoginType}";

        if (!_memoryCache.TryGetValue(resetTokenCacheKey, out string? cachedToken) || cachedToken != request.ResetToken)
        {
            throw new ArgumentException("Invalid or expired reset token. Please verify OTP again.");
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (normalizedLoginType == AuthConstants.UserLoginType)
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken);
            if (user == null) throw new KeyNotFoundException("User not found.");

            user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
            user.UpdatedAt = now;
            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.Email == request.Email, cancellationToken);
            if (staff == null) throw new KeyNotFoundException("Staff not found.");

            staff.PasswordHash = _passwordHasher.Hash(request.NewPassword);
            staff.UpdatedAt = now;
            _staffRepository.Update(staff);
            await _staffRepository.SaveChangesAsync(cancellationToken);
        }

        // Remove token after successful reset
        _memoryCache.Remove(resetTokenCacheKey);
    }

    private sealed class RegistrationCacheData
    {
        public string FullName { get; init; } = string.Empty;
        public string Email { get; init; } = string.Empty;
        public string Phone { get; init; } = string.Empty;
        public string PasswordHash { get; init; } = string.Empty;
        public string Otp { get; init; } = string.Empty;
        public int FailedAttempts { get; set; }
    }

    public async Task<LoginResponse> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var authToken = await _authTokenRepository.FirstOrDefaultAsync(
            t => t.TokenHash == tokenHash && t.Purpose == AuthConstants.RefreshTokenPurpose,
            cancellationToken);

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (authToken == null || authToken.UsedAt != null || authToken.ExpiresAt < now)
        {
            throw new InvalidAuthTokenException();
        }

        authToken.UsedAt = now;
        _authTokenRepository.Update(authToken);

        string role;
        string loginType;
        string email;
        string fullName;
        Guid subjectId;
        AppUser? appUser;

        if (authToken.AppUserId != null)
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.AppUserId == authToken.AppUserId, cancellationToken)
                ?? throw new InvalidAuthTokenException();
            EnsureAccountEnabled(user.Status);
            role = user.UserType;
            loginType = AuthConstants.UserLoginType;
            email = user.Email;
            fullName = user.FullName;
            subjectId = user.AppUserId;
            appUser = user;
        }
        else if (authToken.StaffId != null)
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffId == authToken.StaffId, cancellationToken)
                ?? throw new InvalidAuthTokenException();
            EnsureAccountEnabled(staff.Status);
            role = staff.Position;
            loginType = AuthConstants.StaffLoginType;
            email = staff.Email;
            fullName = staff.FullName;
            subjectId = staff.StaffId;
            appUser = null;
        }
        else
        {
            throw new InvalidAuthTokenException();
        }

        return await IssueTokenAsync(
            subjectId,
            role,
            loginType,
            email,
            fullName,
            appUser,
            cancellationToken);
    }

    private async Task<LoginResponse> IssueTokenAsync(
        Guid subjectId,
        string role,
        string loginType,
        string email,
        string fullName,
        AppUser? appUser,
        CancellationToken cancellationToken)
    {
        var issuedToken = _accessTokenProvider.Create(subjectId, role, loginType, email);
        var refreshTokenString = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var authAccessToken = new AuthToken
        {
            TokenId = Guid.NewGuid(),
            AppUserId = loginType == AuthConstants.UserLoginType ? subjectId : null,
            StaffId = loginType == AuthConstants.StaffLoginType ? subjectId : null,
            Purpose = AuthConstants.AccessTokenPurpose,
            TokenHash = HashToken(issuedToken.Value),
            ExpiresAt = issuedToken.ExpiresAt,
            CreatedAt = now
        };

        var authRefreshToken = new AuthToken
        {
            TokenId = Guid.NewGuid(),
            AppUserId = loginType == AuthConstants.UserLoginType ? subjectId : null,
            StaffId = loginType == AuthConstants.StaffLoginType ? subjectId : null,
            Purpose = AuthConstants.RefreshTokenPurpose,
            TokenHash = HashToken(refreshTokenString),
            ExpiresAt = now.AddDays(90),
            CreatedAt = now
        };

        await _authTokenRepository.AddAsync(authAccessToken, cancellationToken);
        await _authTokenRepository.AddAsync(authRefreshToken, cancellationToken);
        await _authTokenRepository.SaveChangesAsync(cancellationToken);

        return AuthMappings.ToLoginResponse(
            subjectId,
            role,
            loginType,
            email,
            fullName,
            issuedToken.Value,
            issuedToken.ExpiresAt,
            refreshTokenString,
            appUser);
    }

    private async Task EnsureEmailAndPhoneAvailableAsync(
        string email,
        string phone,
        CancellationToken cancellationToken)
    {
        if (await _userRepository.ExistsAsync(u => u.Email == email, cancellationToken))
            throw new ConflictException("Email is already registered.");
        if (await _userRepository.ExistsAsync(u => u.PhoneNumber == phone, cancellationToken))
            throw new ConflictException("Phone number is already registered.");
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string NormalizePhone(string phone) => phone.Replace(" ", string.Empty).Trim();

    private static string RegistrationCacheKey(string normalizedEmail) => $"REG_OTP_{normalizedEmail}";

    private static bool FixedTimeEquals(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(actual));

    private static string NormalizeLoginType(string loginType)
    {
        if (string.Equals(loginType, AuthConstants.UserLoginType, StringComparison.OrdinalIgnoreCase))
            return AuthConstants.UserLoginType;
        if (string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase))
            return AuthConstants.StaffLoginType;
        throw new ArgumentException("Unsupported login type.", nameof(loginType));
    }

    private static void EnsureAccountEnabled(string status)
    {
        if (AuthConstants.BlockedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new AccountDisabledException();
    }

    private static string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
