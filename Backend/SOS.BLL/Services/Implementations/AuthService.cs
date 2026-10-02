using System.Security.Cryptography;
using System.Text;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Auth;
using SOS.Shared.Exceptions;
using Microsoft.Extensions.Caching.Memory;

namespace SOS.BLL.Services.Implementations;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IAuthTokenRepository _authTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenProvider _accessTokenProvider;
    private readonly TimeProvider _timeProvider;
    private readonly IMemoryCache _memoryCache;
    private readonly IEmailSender _emailSender;

    public AuthService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IAuthTokenRepository authTokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenProvider accessTokenProvider,
        TimeProvider timeProvider,
        IMemoryCache memoryCache,
        IEmailSender emailSender)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _authTokenRepository = authTokenRepository;
        _passwordHasher = passwordHasher;
        _accessTokenProvider = accessTokenProvider;
        _timeProvider = timeProvider;
        _memoryCache = memoryCache;
        _emailSender = emailSender;
    }

    public async Task<LoginResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var loginType = NormalizeLoginType(request.LoginType);

        if (loginType == AuthConstants.UserLoginType)
        {
            var user = await _userRepository.FirstOrDefaultAsync(
                candidate => candidate.Email == request.Username,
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
            candidate => candidate.Email == request.Username,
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
        if (string.Equals(request.OldPassword, request.NewPassword, StringComparison.Ordinal))
            throw new ArgumentException("The new password must be different from the current password.", nameof(request));

        var normalizedLoginType = NormalizeLoginType(loginType);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (normalizedLoginType == AuthConstants.UserLoginType)
        {
            var user = await _userRepository.FirstOrDefaultAsync(
                candidate => candidate.AppUserId == userId,
                cancellationToken) ?? throw new KeyNotFoundException();
            if (!_passwordHasher.Verify(request.OldPassword, user.PasswordHash))
                throw new AuthenticationFailedException();

            user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
            user.UpdatedAt = now;
            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
            return;
        }

        var staff = await _staffRepository.FirstOrDefaultAsync(
            candidate => candidate.StaffId == userId,
            cancellationToken) ?? throw new KeyNotFoundException();
        if (!_passwordHasher.Verify(request.OldPassword, staff.PasswordHash))
            throw new AuthenticationFailedException();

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
        if (userId == Guid.Empty) throw new ArgumentException(null, nameof(userId));
        var normalizedLoginType = NormalizeLoginType(loginType);
        var authToken = await _authTokenRepository.FirstOrDefaultAsync(
            token => token.TokenHash == HashToken(request.Token),
            cancellationToken);

        var belongsToCaller = normalizedLoginType == AuthConstants.UserLoginType
            ? authToken?.AppUserId == userId
            : authToken?.StaffId == userId;
        if (authToken is null || !belongsToCaller)
            throw new InvalidAuthTokenException();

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
        // 1. Validate if email already exists
        var existingUser = await _userRepository.FirstOrDefaultAsync(
            u => u.Email == request.Email, cancellationToken);

        if (existingUser != null)
        {
            throw new ArgumentException("Email is already registered.");
        }

        // 2. Generate OTP
        var otp = RandomNumberGenerator.GetInt32(100000, 999999).ToString();

        // 3. Store in cache (expires in 5 minutes)
        var cacheKey = $"REG_OTP_{request.Email.ToLowerInvariant()}";
        var registrationData = new RegistrationCacheData
        {
            Request = request,
            Otp = otp
        };

        _memoryCache.Set(
            cacheKey,
            registrationData,
            TimeSpan.FromMinutes(5));

        // 4. Send Email
        var subject = "SOS SAFETY - Verification Code";
        var body = $"Your verification code is: {otp}. It will expire in 5 minutes.";
        await _emailSender.SendEmailAsync(request.Email, subject, body, cancellationToken);

        return "OTP sent successfully.";
    }

    public async Task VerifyRegistrationOtpAsync(
        VerifyOtpRequest request,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = $"REG_OTP_{request.Email.ToLowerInvariant()}";

        if (!_memoryCache.TryGetValue(cacheKey, out RegistrationCacheData? cachedData) || cachedData == null)
        {
            throw new ArgumentException("OTP expired or invalid email.");
        }

        if (cachedData.Otp != request.Otp)
        {
            throw new ArgumentException("Invalid OTP.");
        }

        var registerRequest = cachedData.Request;

        // OTP is valid. Proceed to create user.
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var newUser = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = registerRequest.Email,
            PhoneNumber = registerRequest.Phone,
            FullName = registerRequest.FullName,
            PasswordHash = _passwordHasher.Hash(registerRequest.Password),
            UserType = "Customer", // Default user type must match constraint ('Customer', 'Supporter')
            Status = "active", // Status must be lowercase to match constraint ('pending', 'active', 'suspended', 'deleted')
            ConnectionCode = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            CreatedAt = now,
            UpdatedAt = now,
            ContentTemplate = "Tôi đang gặp nguy hiểm, xin hãy giúp đỡ!",
            CountdownSeconds = 5,
            AutoRecordEvidence = false,
            NotifyContacts = true,
            ShareLiveLocation = true,
            SosSettingsUpdatedAt = now,
            EmailVerifiedAt = now
        };

        await _userRepository.AddAsync(newUser, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        // Remove from cache once successfully registered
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
        public RegisterRequest Request { get; init; } = null!;
        public string Otp { get; init; } = string.Empty;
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

        return new LoginResponse
        {
            Token = issuedToken.Value,
            UserId = subjectId,
            FullName = fullName,
            Email = email,
            Role = role,
            LoginType = loginType,
            ExpiresAt = issuedToken.ExpiresAt,
            RefreshToken = refreshTokenString,
            PhoneNumber = appUser?.PhoneNumber,
            AvatarUrl = appUser?.AvatarUrl,
            CredibilityScore = appUser?.CredibilityScore ?? 0,
            SupporterStatus = appUser?.SupporterStatus,
            ContentTemplate = appUser?.ContentTemplate ?? string.Empty,
            CountdownSeconds = appUser?.CountdownSeconds ?? 5,
            AutoRecordEvidence = appUser?.AutoRecordEvidence ?? false,
            NotifyContacts = appUser?.NotifyContacts ?? true,
            ShareLiveLocation = appUser?.ShareLiveLocation ?? true,
            SosSettingsUpdatedAt = appUser?.SosSettingsUpdatedAt,
            UpdatedAt = appUser?.UpdatedAt
        };
    }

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
        if (string.Equals(status, "Banned", StringComparison.OrdinalIgnoreCase))
            throw new AccountDisabledException();
    }

    private static string HashToken(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
