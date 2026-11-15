using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SOS.BLL.DTOs.Evidence;
using SOS.BLL.Exceptions;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class EvidencePinRecoveryService
{
    private const int OtpLifetimeSeconds = 60;
    private const int MaximumOtpAttempts = 5;
    private static readonly TimeSpan RecoveryTokenLifetime = TimeSpan.FromMinutes(5);
    private static readonly Regex PinPattern = new("^[0-9]{6}$", RegexOptions.CultureInvariant);
    private static readonly Regex BcryptHashPattern = new(
        "^\\$2[aby]\\$[0-9]{2}\\$.{53}$",
        RegexOptions.CultureInvariant);

    private readonly IUserRepository _users;
    private readonly IAuthTokenRepository _tokens;
    private readonly IEvidenceRepository _evidence;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IVerificationTokenHasher _tokenHasher;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailSender _emails;
    private readonly TimeProvider _time;

    public EvidencePinRecoveryService(
        IUserRepository users,
        IAuthTokenRepository tokens,
        IEvidenceRepository evidence,
        IAuthUnitOfWork unitOfWork,
        IVerificationTokenHasher tokenHasher,
        IPasswordHasher passwordHasher,
        IEmailSender emails,
        TimeProvider time)
    {
        _users = users;
        _tokens = tokens;
        _evidence = evidence;
        _unitOfWork = unitOfWork;
        _tokenHasher = tokenHasher;
        _passwordHasher = passwordHasher;
        _emails = emails;
        _time = time;
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public async Task<EvidencePinRecoveryChallengeResponse> RequestAsync(
        RequestEvidencePinRecoveryRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        var delivery = await _unitOfWork.ExecuteAsync(
            LockKey(request.UserId),
            async ct =>
            {
                var user = await _users.FirstOrDefaultAsync(
                    item => item.AppUserId == request.UserId,
                    ct) ?? throw new KeyNotFoundException("User not found.");
                var password = await _evidence.GetPasswordAsync(request.UserId, ct);
                if (password is null || !BcryptHashPattern.IsMatch(password.PasswordHash))
                    throw new ConflictException("Create an Evidence PIN before requesting recovery.");

                var latest = await _tokens.FindLatestAsync(
                    request.UserId,
                    false,
                    AuthConstants.EvidenceRecoveryPurpose,
                    ct);
                var now = Now;
                if (latest is not null && latest.CreatedAt.AddSeconds(OtpLifetimeSeconds) > now)
                {
                    var retryAfter = Math.Max(
                        1,
                        (int)Math.Ceiling((latest.CreatedAt.AddSeconds(OtpLifetimeSeconds) - now).TotalSeconds));
                    throw new AuthRateLimitException(retryAfter);
                }

                await _tokens.InvalidateAsync(
                    request.UserId,
                    false,
                    AuthConstants.EvidenceRecoveryPurpose,
                    now,
                    ct);
                var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var token = new AuthToken
                {
                    TokenId = Guid.NewGuid(),
                    AppUserId = request.UserId,
                    Purpose = AuthConstants.EvidenceRecoveryPurpose,
                    CreatedAt = now,
                    ExpiresAt = now.AddSeconds(OtpLifetimeSeconds),
                };
                token.TokenHash = _tokenHasher.HashOtp(token.TokenId, token.Purpose, otp);
                await _tokens.AddAsync(token, ct);
                return (Email: user.Email, Otp: otp);
            },
            cancellationToken);

        try
        {
            await _emails.SendEmailAsync(
                delivery.Email,
                "SOS SAFETY - Evidence PIN Recovery Code",
                $"Your Evidence PIN recovery code is: {delivery.Otp}. It will expire in 60 seconds.",
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new EvidenceRecoveryEmailUnavailableException(exception);
        }

        return new EvidencePinRecoveryChallengeResponse(OtpLifetimeSeconds);
    }

    public async Task<EvidencePinRecoveryVerificationResponse> VerifyOtpAsync(
        VerifyEvidencePinRecoveryRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        if (!Regex.IsMatch(request.Otp, "^[0-9]{6}$", RegexOptions.CultureInvariant))
            throw new RequestValidationException("OTP must contain exactly 6 digits.");

        var outcome = await _unitOfWork.ExecuteAsync(
            LockKey(request.UserId),
            async ct =>
            {
                var token = await GetUsableTokenAsync(request.UserId, ct);
                token.AttemptCount++;
                if (!_tokenHasher.VerifyOtp(token.TokenId, token.Purpose, request.Otp, token.TokenHash))
                {
                    if (token.AttemptCount >= MaximumOtpAttempts) token.UsedAt = Now;
                    return new EvidencePinRecoveryVerificationResponse(string.Empty, token.ExpiresAt);
                }

                var recoveryToken = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
                token.TokenHash = _tokenHasher.HashRandomToken(recoveryToken);
                token.AttemptCount = 0;
                token.ExpiresAt = Now.Add(RecoveryTokenLifetime);
                return new EvidencePinRecoveryVerificationResponse(recoveryToken, token.ExpiresAt);
            },
            cancellationToken);
        if (string.IsNullOrEmpty(outcome.RecoveryToken))
            throw new RequestValidationException("Invalid OTP or too many invalid attempts.");
        return outcome;
    }

    public Task<EvidenceAccessStatusResponse> ResetAsync(
        ResetEvidencePinRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(request.UserId);
        ValidatePin(request.NewPin);
        if (!string.Equals(request.NewPin, request.ConfirmNewPin, StringComparison.Ordinal))
            throw new RequestValidationException("The two new PIN values do not match.");
        if (string.IsNullOrWhiteSpace(request.RecoveryToken))
            throw new RequestValidationException("Evidence PIN recovery session is invalid.");

        return _unitOfWork.ExecuteAsync(
            LockKey(request.UserId),
            async ct =>
            {
                var token = await GetUsableTokenAsync(request.UserId, ct);
                var suppliedHash = _tokenHasher.HashRandomToken(request.RecoveryToken);
                if (!FixedTimeEquals(suppliedHash, token.TokenHash))
                    throw new RequestValidationException("Evidence PIN recovery session is invalid or expired.");

                var password = await _evidence.GetPasswordAsync(request.UserId, ct);
                if (password is null || !BcryptHashPattern.IsMatch(password.PasswordHash))
                    throw new ConflictException("Create an Evidence PIN before requesting recovery.");
                password.PasswordHash = _passwordHasher.Hash(request.NewPin);
                password.FailedAttemptCount = 0;
                password.LockedUntil = null;
                password.UpdatedAt = Now;
                token.UsedAt = Now;
                return new EvidenceAccessStatusResponse(
                    password.IsEnabled,
                    true,
                    null);
            },
            cancellationToken);
    }

    private async Task<AuthToken> GetUsableTokenAsync(Guid userId, CancellationToken cancellationToken)
    {
        var token = await _tokens.FindLatestAsync(
            userId,
            false,
            AuthConstants.EvidenceRecoveryPurpose,
            cancellationToken);
        if (token is null || token.UsedAt is not null || token.ExpiresAt <= Now || token.AttemptCount >= MaximumOtpAttempts)
            throw new RequestValidationException("Evidence PIN recovery session is invalid or expired.");
        return token;
    }

    private static bool FixedTimeEquals(string first, string second) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(first),
            Encoding.UTF8.GetBytes(second));

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty) throw new RequestValidationException("A user is required.");
    }

    private static void ValidatePin(string pin)
    {
        if (!PinPattern.IsMatch(pin ?? string.Empty))
            throw new RequestValidationException("PIN must contain exactly 6 digits.");
    }

    private static string LockKey(Guid userId) => $"evidence-recovery:{userId:N}";

}
