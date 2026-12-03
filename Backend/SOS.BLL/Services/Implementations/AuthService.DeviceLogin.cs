using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.DAL.Entities;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed partial class AuthService
{
    private const string DeviceLoginOtpPurpose = "mobile_device_login";
    private static readonly TimeSpan DeviceChallengeLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DeviceOtpLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DeviceOtpCooldown = TimeSpan.FromMinutes(1);
    private const int DeviceOtpAttemptLimit = 5;

    private sealed record MobileSignIn(LoginResponse? Session, bool EmailNotice = false, bool NewDevice = false,
        DeviceLoginVerification? Verification = null, Guid? RequestId = null, string? PreviousPushToken = null);

    private async Task<MobileSignIn> BeginLoginAsync(AccountOwner owner, string type, string platform,
        string? deviceIdentifier, string? deviceName, CancellationToken ct)
    {
        var device = NewLoginDevice(owner, type, platform, deviceIdentifier, deviceName);
        var now = device.CreatedAt;
        if (deviceChallenges is null || type != AuthConstants.UserLoginType || device.Platform is not ("android" or "ios"))
        {
            await devices.AddAsync(device, ct);
            return new MobileSignIn(IssueToken(owner, type, device));
        }

        var known = await devices.ExistsAsync(item => item.AppUserId == owner.Id &&
            (item.Platform == "android" || item.Platform == "ios") &&
            item.DeviceIdentifier == device.DeviceIdentifier, ct);
        if (!known)
        {
            var previous = await devices.FindLatestActiveMobileAsync(owner.Id, now, ct);
            if (previous is not null && await IsAccessTokenActiveAsync(owner.Id, type, previous.LoginDeviceId, ct))
            {
                var proof = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                var challenge = new DeviceLoginChallenge(device.LoginDeviceId, previous.LoginDeviceId,
                    device.DeviceIdentifier, device.DeviceName ?? device.Platform, device.Platform,
                    hashes.HashRandomToken(proof), CredentialVersion(owner), now, now + DeviceChallengeLifetime);
                await deviceChallenges.WriteAsync(owner.Id, challenge, ct);
                return new MobileSignIn(null,
                    Verification: new DeviceLoginVerification(owner.Id, proof, challenge.ExpiresAt),
                    RequestId: challenge.Id, PreviousPushToken: previous.PushToken);
            }
        }

        var hasActiveSameDevice = known && await devices.ExistsAsync(item => item.AppUserId == owner.Id &&
            (item.Platform == "android" || item.Platform == "ios") && item.DeviceIdentifier == device.DeviceIdentifier &&
            item.RevokedAt == null && item.ExpiresAt > now, ct);
        await devices.AddAsync(device, ct);
        return new MobileSignIn(IssueToken(owner, type, device), EmailNotice: !hasActiveSameDevice, NewDevice: !known);
    }

    private LoginDevice NewLoginDevice(AccountOwner owner, string type, string platform, string? identifier, string? name)
    {
        var now = Now;
        return new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = type == AuthConstants.UserLoginType ? owner.Id : null,
            StaffId = type == AuthConstants.StaffLoginType ? owner.Id : null,
            DeviceIdentifier = string.IsNullOrWhiteSpace(identifier) ? Guid.NewGuid().ToString("N") : identifier.Trim(),
            DeviceName = name?.Trim(),
            Platform = platform.Trim().ToLowerInvariant(),
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.AddDays(90)
        };
    }

    private async Task<LoginResponse> DeliverLoginAsync(MobileSignIn signIn, CancellationToken ct)
    {
        if (signIn.Verification is { } verification)
        {
            if (devicePush is not null && signIn.PreviousPushToken is { Length: > 0 } pushToken &&
                signIn.RequestId is { } requestId)
            {
                using var pushTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                pushTimeout.CancelAfter(TimeSpan.FromSeconds(3));
                try { await devicePush.SendDeviceLoginApprovalAsync(pushToken, requestId, Now, pushTimeout.Token); }
                catch (Exception error) { logger?.LogWarning(error, "Device login approval push could not be sent."); }
            }
            throw new DeviceLoginVerificationRequiredException(verification);
        }

        var session = signIn.Session!;
        if (signIn.EmailNotice)
        {
            var title = signIn.NewDevice ? "New device sign-in" : "Device signed in again";
            using var emailTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await emails.SendEmailAsync(session.Email, $"SOS SAFETY - {title}",
                    $"{title} on {Now:yyyy-MM-dd HH:mm} UTC. If this was not you, reset your password and contact support.",
                    emailTimeout.Token);
            }
            catch (Exception error) { logger?.LogWarning(error, "Device login email could not be sent."); }
        }
        return session;
    }

    public async Task<PendingDeviceLogin?> GetPendingDeviceLoginAsync(Guid accountId, Guid sessionId, CancellationToken ct)
    {
        var challenge = await ChallengeStore.ReadAsync(accountId, ct);
        return challenge is not null && challenge.PreviousSessionId == sessionId &&
            challenge.Approved is null && challenge.ExpiresAt > Now
            ? new PendingDeviceLogin(challenge.Id, challenge.DeviceName, challenge.ExpiresAt)
            : null;
    }

    public async Task DecideDeviceLoginAsync(Guid accountId, Guid sessionId, DeviceLoginDecision decision, CancellationToken ct)
    {
        await unitOfWork.ExecuteAsync(OwnerKey(accountId), async lockedCt =>
        {
            var challenge = await ChallengeStore.ReadAsync(accountId, lockedCt);
            if (challenge is null || challenge.Id != decision.Id || challenge.PreviousSessionId != sessionId ||
                challenge.Approved is not null || challenge.ExpiresAt <= Now ||
                !await IsAccessTokenActiveAsync(accountId, AuthConstants.UserLoginType, sessionId, lockedCt) ||
                await devices.ExistsAsync(item => item.LoginDeviceId == decision.Id, lockedCt))
                throw new ConflictException("This device sign-in request is no longer available.");
            await ChallengeStore.WriteAsync(accountId, challenge with { Approved = decision.Approved }, lockedCt);
            return true;
        }, ct);
    }

    public async Task SendDeviceLoginOtpAsync(DeviceLoginProof proof, CancellationToken ct)
    {
        var delivery = await unitOfWork.ExecuteAsync(OwnerKey(proof.AccountId), async lockedCt =>
        {
            var (challenge, owner) = await VerifyDeviceLoginProofAsync(proof, lockedCt);
            if (challenge.Approved == true)
                throw new ConflictException("This request is approved. Continue on the new device.");
            if (challenge.OtpAttempts >= DeviceOtpAttemptLimit)
                throw new ConflictException("Too many incorrect codes. Start sign-in again.");
            if (!await ChallengeStore.ReserveOtpEmailAsync(proof.AccountId, DeviceOtpCooldown, lockedCt))
                throw new AuthRateLimitException((int)DeviceOtpCooldown.TotalSeconds);

            var otp = GenerateOtp();
            await ChallengeStore.WriteAsync(proof.AccountId, challenge with
            {
                OtpHash = hashes.HashOtp(challenge.Id, DeviceLoginOtpPurpose, otp),
                OtpExpiresAt = Now + DeviceOtpLifetime
            }, lockedCt);
            return (owner.Email, Otp: otp);
        }, ct);
        try
        {
            await emails.SendEmailAsync(delivery.Email, "SOS SAFETY - Device sign-in code",
                $"Your device sign-in code is {delivery.Otp}. It is valid for up to 5 minutes. Do not share this code.", ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            throw new DeviceLoginEmailUnavailableException(error);
        }
    }

    public async Task<LoginResponse?> CompleteDeviceLoginAsync(DeviceLoginProof proof, CancellationToken ct)
    {
        var result = await unitOfWork.ExecuteAsync(OwnerKey(proof.AccountId), async lockedCt =>
        {
            var (challenge, owner) = await VerifyDeviceLoginProofAsync(proof, lockedCt);
            if (challenge.Approved != true)
            {
                if (string.IsNullOrEmpty(proof.Otp)) return (SignIn: (MobileSignIn?)null, InvalidOtp: false);
                if (challenge.OtpHash is null || challenge.OtpExpiresAt <= Now || challenge.OtpAttempts >= DeviceOtpAttemptLimit)
                    return (SignIn: (MobileSignIn?)null, InvalidOtp: true);
                if (!hashes.VerifyOtp(challenge.Id, DeviceLoginOtpPurpose, proof.Otp, challenge.OtpHash))
                {
                    await ChallengeStore.WriteAsync(proof.AccountId,
                        challenge with { OtpAttempts = challenge.OtpAttempts + 1 }, lockedCt);
                    return (SignIn: (MobileSignIn?)null, InvalidOtp: true);
                }
            }

            var previous = await devices.FirstOrDefaultAsync(
                item => item.LoginDeviceId == challenge.PreviousSessionId && item.AppUserId == owner.Id, lockedCt);
            if (previous is not null)
            {
                previous.RevokedAt ??= Now;
                previous.PushToken = null;
                previous.PushTokenUpdatedAt = null;
            }
            // The challenge ID is the primary key of the resulting session, so a retry cannot create a second session.
            var device = NewLoginDevice(owner, AuthConstants.UserLoginType, challenge.Platform,
                challenge.DeviceIdentifier, challenge.DeviceName);
            device.LoginDeviceId = challenge.Id;
            await devices.AddAsync(device, lockedCt);
            var signIn = IssueToken(owner, AuthConstants.UserLoginType, device);
            return (SignIn: (MobileSignIn?)new MobileSignIn(signIn, EmailNotice: true, NewDevice: true), InvalidOtp: false);
        }, ct);

        if (result.InvalidOtp) throw new RequestValidationException("The device sign-in code is invalid or expired.");
        return result.SignIn is null ? null : await DeliverLoginAsync(result.SignIn, ct);
    }

    private async Task<(DeviceLoginChallenge Challenge, AccountOwner Owner)> VerifyDeviceLoginProofAsync(
        DeviceLoginProof proof, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(proof.VerificationToken) || proof.VerificationToken.Length != 64)
            throw new InvalidAuthTokenException();
        var challenge = await ChallengeStore.ReadAsync(proof.AccountId, ct);
        if (challenge is null || challenge.ExpiresAt <= Now ||
            !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(challenge.VerificationHash),
                Convert.FromHexString(hashes.HashRandomToken(proof.VerificationToken))))
            throw new InvalidAuthTokenException("Device sign-in request expired or was replaced. Please sign in again.");
        if (challenge.Approved == false) throw new ConflictException("The previous device declined this sign-in.");
        if (await devices.ExistsAsync(item => item.LoginDeviceId == challenge.Id, ct))
            throw new ConflictException("This sign-in already completed. Please sign in again.");
        var owner = await FindOwnerByIdAsync(proof.AccountId, AuthConstants.UserLoginType, ct)
            ?? throw new InvalidAuthTokenException();
        EnsureEnabled(owner);
        if (CredentialVersion(owner) != challenge.CredentialVersion ||
            owner.User is { } user && AccountSuspensionState.InvalidatesSession(user, challenge.CreatedAt, Now))
            throw new InvalidAuthTokenException("Account security changed. Please sign in again.");
        return (challenge, owner);
    }

    private string CredentialVersion(AccountOwner owner) =>
        hashes.HashRandomToken($"{owner.PasswordHash}|{owner.GoogleSub}|{owner.Email}");

    private IDeviceLoginChallengeStore ChallengeStore =>
        deviceChallenges ?? throw new InvalidOperationException("Device login verification is unavailable.");
}
