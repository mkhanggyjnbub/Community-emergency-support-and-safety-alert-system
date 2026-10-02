using System.Security.Cryptography;
using System.Text;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Auth;
using SOS.Shared.Exceptions;

namespace SOS.BLL.Services.Implementations;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IAuthTokenRepository _authTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenProvider _accessTokenProvider;
    private readonly TimeProvider _timeProvider;

    public AuthService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IAuthTokenRepository authTokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenProvider accessTokenProvider,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _authTokenRepository = authTokenRepository;
        _passwordHasher = passwordHasher;
        _accessTokenProvider = accessTokenProvider;
        _timeProvider = timeProvider;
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
        var authToken = new AuthToken
        {
            TokenId = Guid.NewGuid(),
            AppUserId = loginType == AuthConstants.UserLoginType ? subjectId : null,
            StaffId = loginType == AuthConstants.StaffLoginType ? subjectId : null,
            Purpose = AuthConstants.AccessTokenPurpose,
            TokenHash = HashToken(issuedToken.Value),
            ExpiresAt = issuedToken.ExpiresAt,
            CreatedAt = _timeProvider.GetUtcNow().UtcDateTime
        };
        await _authTokenRepository.AddAsync(authToken, cancellationToken);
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
