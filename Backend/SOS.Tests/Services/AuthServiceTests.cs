using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Validators;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AuthServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 29, 1, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task LoginAsync_WithValidUser_IssuesAndPersistsHashedToken()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "Active",
            PasswordHash = "stored-hash",
            ContentTemplate = "Please help me",
            CountdownSeconds = 3,
            AutoRecordEvidence = true,
            NotifyContacts = false,
            NotifySafetyCircle = true
        };
        var tokenRepository = new AuthTokenRepositoryStub();
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        var response = await service.LoginAsync(new LoginRequest
        {
            Username = user.Email,
            Password = "correct-password",
            LoginType = "user"
        });

        Assert.AreEqual("signed-token", response.Token);
        Assert.AreEqual(user.AppUserId, response.UserId);
        Assert.AreEqual(user.Email, response.Email);
        Assert.AreEqual(user.UserType, response.Role);
        Assert.AreEqual(user.ContentTemplate, response.ContentTemplate);
        Assert.AreEqual(user.CountdownSeconds, response.CountdownSeconds);
        Assert.AreEqual(user.AutoRecordEvidence, response.AutoRecordEvidence);
        Assert.AreEqual(user.NotifyContacts, response.NotifyContacts);
        Assert.AreEqual(user.NotifySafetyCircle, response.NotifySafetyCircle);
        Assert.AreEqual(user.UseContactSettings, response.UseContactSettings);
        Assert.AreEqual(AuthConstants.UserLoginType, response.LoginType);
        Assert.AreEqual(0, tokenRepository.Tokens.Count);
    }

    [TestMethod]
    public async Task LoginAsync_WithInvalidPassword_DoesNotIssueToken()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "Active",
            PasswordHash = "stored-hash"
        };
        var tokenRepository = new AuthTokenRepositoryStub();
        var tokenProvider = new AccessTokenProviderStub("signed-token", Now.AddDays(7));
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: false),
            tokenProvider);

        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = user.Email,
                Password = "wrong-password",
                LoginType = AuthConstants.UserLoginType
            }));

        Assert.AreEqual(0, tokenProvider.CreateCallCount);
        Assert.IsNull(tokenRepository.Added);
    }

    [TestMethod]
    public async Task ChangePasswordAsync_HashesPasswordBeforeSaving()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "Active",
            PasswordHash = "old-hash"
        };
        var userRepository = new UserRepositoryStub(user);
        var passwordHasher = new PasswordHasherStub(verifyResult: true);
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            passwordHasher,
            new AccessTokenProviderStub("unused", Now.AddDays(7)));

        await service.ChangePasswordAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            new ChangePasswordRequest
            {
                OldPassword = "old-password",
                NewPassword = "Str0ng!Password",
                ConfirmPassword = "Str0ng!Password"
            });

        Assert.AreEqual("hashed:Str0ng!Password", user.PasswordHash);
        Assert.AreEqual(Now.UtcDateTime, user.UpdatedAt);

    }

    [TestMethod]
    public async Task Logout_RejectsAnotherOwnersDevice()
    {
        var devices = new LoginDeviceRepositoryStub();
        var foreign = new LoginDevice { LoginDeviceId = Guid.NewGuid(), AppUserId = Guid.NewGuid(), ExpiresAt = Now.AddDays(1).UtcDateTime };
        devices.Devices.Add(foreign);
        var service = CreateService(new UserRepositoryStub(EnabledUser()), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => service.LogoutAsync(Guid.NewGuid(), "USER", foreign.LoginDeviceId));
        Assert.IsNull(foreign.RevokedAt);
    }

    [TestMethod]
    public async Task IsAccessTokenActive_RejectsRevokedExpiredOrForeignSessions()
    {
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var device = new LoginDevice { LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId, ExpiresAt = Now.AddDays(1).UtcDateTime };
        devices.Devices.Add(device);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);
        Assert.IsTrue(await service.IsAccessTokenActiveAsync(user.AppUserId, "USER", device.LoginDeviceId));
        Assert.IsFalse(await service.IsAccessTokenActiveAsync(Guid.NewGuid(), "USER", device.LoginDeviceId));
        device.RevokedAt = Now.UtcDateTime;
        Assert.IsFalse(await service.IsAccessTokenActiveAsync(user.AppUserId, "USER", device.LoginDeviceId));
        device.RevokedAt = null;
        device.ExpiresAt = Now.UtcDateTime;
        Assert.IsFalse(await service.IsAccessTokenActiveAsync(user.AppUserId, "USER", device.LoginDeviceId));
    }

    [TestMethod]
    public async Task LoginAsync_WithSuspendedAccount_ThrowsAccountDisabled()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "suspended",
            PasswordHash = "stored-hash"
        };
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = user.Email,
                Password = "correct-password",
                LoginType = AuthConstants.UserLoginType
            }));
    }

    [TestMethod]
    public async Task LoginAsync_WithMissingPassword_ThrowsValidationBeforeLookup()
    {
        var service = CreateService(
            new UserRepositoryStub(null),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = "user@example.com",
                Password = "",
                LoginType = "user"
            }));

        CollectionAssert.Contains(exception.Errors.ToArray(), "Password is required.");
    }

    [TestMethod]
    public async Task Registration_WithValidOtp_CreatesCustomerWithHashedPassword()
    {
        var userRepository = new UserRepositoryStub(null);
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);

        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("New.User@Example.com "));
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest
        {
            ChallengeId = challenge.ChallengeId,
            Email = "new.user@example.com",
            Otp = emailSender.LastOtp
        });

        var created = userRepository.Added;
        Assert.IsNotNull(created);
        Assert.AreEqual("new.user@example.com", created.Email);
        Assert.AreEqual("0918765432", created.PhoneNumber);
        Assert.AreEqual("hashed:Str0ng!Pass", created.PasswordHash);
        Assert.AreEqual(AuthConstants.CustomerUserType, created.UserType);
        Assert.AreEqual(AuthConstants.ActiveStatus, created.Status);

    }

    [TestMethod]
    public async Task Registration_WithExistingEmail_ThrowsConflict()
    {
        var existing = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "new.user@example.com",
            FullName = "Existing",
            UserType = "Customer",
            Status = "active"
        };
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            new UserRepositoryStub(existing),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com")));

        Assert.IsNull(emailSender.LastBody);
    }

    [TestMethod]
    public async Task Registration_WithWrongOtp_InvalidatesAfterTooManyAttempts()
    {
        var userRepository = new UserRepositoryStub(null);
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com"));
        var wrongOtp = emailSender.LastOtp == "000000" ? "111111" : "000000";
        var attempt = new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new.user@example.com", Otp = wrongOtp };

        for (var i = 0; i < 5; i++)
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                service.VerifyRegistrationOtpAsync(attempt));

        // Even the correct OTP no longer works once the attempt limit is exhausted.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.VerifyRegistrationOtpAsync(new VerifyOtpRequest
            {
                ChallengeId = challenge.ChallengeId,
                Email = "new.user@example.com",
                Otp = emailSender.LastOtp
            }));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual("pending", userRepository.Added?.Status);
        Assert.IsNull(userRepository.Added?.EmailVerifiedAt);
    }

    [TestMethod]
    public void BcryptPasswordHasher_WithMalformedHash_ReturnsFalse()
    {
        var passwordHasher = new BcryptPasswordHasher();

        Assert.IsFalse(passwordHasher.Verify("password", "plain-text-password"));
    }

    private static RegisterRequest ValidRegisterRequest(string email) =>
        new()
        {
            FullName = "New User",
            Phone = "091 876 5432",
            Email = email,
            Password = "Str0ng!Pass"
        };

    private static AppUser EnabledUser() => new()
    {
        AppUserId = Guid.NewGuid(), Email = "user@example.com", FullName = "User",
        UserType = "Customer", Status = "active", PasswordHash = "hash"
    };

    [TestMethod]
    public async Task Logout_RevokesRotatedSessionButKeepsAnotherDevice()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var provider = new AccessTokenProviderStub("access", Now.AddDays(1));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), provider, devices: devices);
        var request = new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER", Platform = "android", DeviceIdentifier = "phone-A" };
        var first = await service.LoginAsync(request);
        var firstSession = provider.LastSessionId;
        var second = await service.LoginAsync(request);
        var rotated = await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = first.RefreshToken });
        Assert.AreEqual(firstSession, provider.LastSessionId);
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = first.RefreshToken }));
        await service.LogoutAsync(user.AppUserId, "USER", firstSession);
        Assert.IsNotNull(devices.Devices[0].RevokedAt);
        Assert.IsNull(devices.Devices[1].RevokedAt);
        Assert.AreEqual("android", devices.Devices[0].Platform);
        Assert.AreEqual("phone-A", devices.Devices[0].DeviceIdentifier);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(64, devices.Devices[0].RefreshTokenHash.Length);
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = rotated.RefreshToken }));
        await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = second.RefreshToken });
    }

    [TestMethod]
    public async Task ChangePassword_WrongCurrentPasswordIsValidationAndKeepsSession()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(false), new AccessTokenProviderStub("access", Now.AddDays(1)));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(
            user.AppUserId, "USER", new ChangePasswordRequest
            { OldPassword = "wrong", NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" }));
        Assert.AreEqual("hash", user.PasswordHash);
    }

    [TestMethod]
    public async Task ChangePassword_RevokesAllDevices()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);
        var login = new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER" };
        var first = await service.LoginAsync(login);
        await service.LoginAsync(login);
        await service.ChangePasswordAsync(user.AppUserId, "USER", new ChangePasswordRequest
        { OldPassword = "password", NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" });
        Assert.IsTrue(devices.Devices.All(d => d.RevokedAt != null));
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = first.RefreshToken }));
    }

    [TestMethod]
    public async Task Login_NormalizesEmailAndLimitsAccountAttempts()
    {
        var user = EnabledUser();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)));
        var request = new LoginRequest { Username = " User@EXAMPLE.com ", Password = "password", LoginType = "USER" };
        for (var attempt = 0; attempt < 10; attempt++)
            Assert.AreEqual(user.AppUserId, (await service.LoginAsync(request)).UserId);
        var error = await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.LoginAsync(request));
        Assert.AreEqual(60, error.RetryAfterSeconds);
    }

    [TestMethod]
    public async Task ForgotPassword_RejectsCorrectOtpAfterFiveWrongGuesses()
    {
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(EnabledUser()), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = "USER@example.com", LoginType = "USER" });
        for (var attempt = 0; attempt < 5; attempt++)
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
                new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = "000000" }));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = sender.LastOtp }));
    }

    [TestMethod]
    public async Task ResetPassword_ValidatesPolicyAndConfirmation_RevokesSessionsAndConsumesToken()
    {
        var user = EnabledUser();
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);
        await service.LoginAsync(new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER" });
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var token = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest
        { Email = " USER@example.com ", LoginType = "USER", Otp = sender.LastOtp });
        var request = new ResetPasswordRequest { Email = " User@Example.com ", LoginType = "USER", ResetToken = token,
            NewPassword = "aaaaaaaa", ConfirmPassword = "aaaaaaaa" };
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResetPasswordAsync(request));
        request.NewPassword = "Str0ng!Pass";
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResetPasswordAsync(request));
        request.ConfirmPassword = request.NewPassword;
        await service.ResetPasswordAsync(request);
        Assert.AreEqual("hashed:Str0ng!Pass", user.PasswordHash);
        Assert.IsTrue(tokens.Tokens.All(t => t.UsedAt != null));
        await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(request));
    }

    [TestMethod]
    public async Task ResendRegistration_EnforcesCooldownAndPreservesRegistrationData()
    {
        var time = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, time);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com" }));
        time.Advance(TimeSpan.FromSeconds(60));
        challenge = await service.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest { ChallengeId = challenge.ChallengeId, Email = "NEW@example.com" });
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com", Otp = sender.LastOtp });
        Assert.AreEqual("hashed:Str0ng!Pass", users.Added?.PasswordHash);
        Assert.AreEqual("0918765432", users.Added?.PhoneNumber);
    }

    [TestMethod]
    public async Task Registration_PersistsOnlyHmacOtpAndRequiresSingleUseActivation()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        Assert.AreEqual("pending", users.Added?.Status);
        Assert.IsNull(users.Added?.EmailVerifiedAt);
        var otp = tokens.Tokens.Single();
        Assert.AreEqual("email_verification", otp.Purpose);
        Assert.AreEqual(users.Added?.AppUserId, otp.AppUserId);
        Assert.AreEqual(CreateHasher().HashOtp(otp.TokenId, otp.Purpose, sender.LastOtp), otp.TokenHash);
        Assert.AreEqual(64, otp.TokenHash.Length);
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.LoginAsync(new LoginRequest { Username = "new@example.com", Password = "password", LoginType = "USER" }));
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com", Otp = sender.LastOtp });
        Assert.IsNotNull(otp.UsedAt);
        Assert.AreEqual("active", users.Added?.Status);
        Assert.IsNotNull(users.Added?.EmailVerifiedAt);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com", Otp = sender.LastOtp }));
        await service.LoginAsync(new LoginRequest { Username = "new@example.com", Password = "password", LoginType = "USER" });
    }

    [TestMethod]
    public async Task Otp_ExpiryIsEnforcedFromPersistedChallenge()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(EnabledUser()), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = "user@example.com", LoginType = "USER" });
        clock.Advance(TimeSpan.FromMinutes(5));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = sender.LastOtp }));
        Assert.AreEqual(0, tokens.Tokens.Single().AttemptCount);
    }

    [TestMethod]
    public async Task ForgotOtpAndResetToken_AreSingleUseAndStoredHashed()
    {
        var user = EnabledUser();
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, devices: devices);
        await service.LoginAsync(new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER" });
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var otpRequest = new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = sender.LastOtp };
        var reset = await service.VerifyForgotPasswordOtpAsync(otpRequest);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(otpRequest));
        var resetRecord = tokens.Tokens.Single(t => t.Purpose == "password_reset");
        Assert.AreEqual(CreateHasher().HashRandomToken(reset), resetRecord.TokenHash);
        Assert.AreNotEqual(reset, resetRecord.TokenHash);
        var request = new ResetPasswordRequest { Email = user.Email, LoginType = "USER", ResetToken = reset, NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" };
        await service.ResetPasswordAsync(request);
        Assert.IsNotNull(resetRecord.UsedAt);
        Assert.IsTrue(devices.Devices.All(d => d.RevokedAt != null));
        await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(request));
    }

    [TestMethod]
    public async Task Resend_InvalidatesOldOtpAndSurvivesNewServiceInstance()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        var old = tokens.Tokens.Single();
        var originalId = old.TokenId;
        var originalHash = old.TokenHash;
        var restarted = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => restarted.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com" }));
        clock.Advance(TimeSpan.FromSeconds(60));
        challenge = await restarted.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com" });
        Assert.AreEqual(originalId, challenge.ChallengeId);
        Assert.AreNotEqual(originalHash, old.TokenHash);
        Assert.IsNull(old.UsedAt);
        Assert.AreEqual(1, tokens.Tokens.Count);
        await restarted.VerifyRegistrationOtpAsync(new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com", Otp = sender.LastOtp });
    }

    [TestMethod]
    public async Task ConcurrentRefresh_AllowsOnlyOneRotationAndPreservesAbsoluteExpiry()
    {
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), devices: devices);
        var login = await service.LoginAsync(new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER" });
        async Task<bool> Rotate()
        {
            try { await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = login.RefreshToken }); return true; }
            catch (InvalidAuthTokenException) { return false; }
        }
        var results = await Task.WhenAll(Rotate(), Rotate());
        Assert.AreEqual(1, results.Count(x => x));
        Assert.AreEqual(Now.AddDays(90).UtcDateTime, devices.Devices.Single().ExpiresAt);
    }

    [TestMethod]
    public async Task StaffLoginAndReset_UseStaffOwnerAndRevokeStaffDevice()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@example.com", FullName = "Staff", Position = "Dispatcher", Status = "active", PasswordHash = "hash", MustChangePassword = true };
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, devices: devices);
        await service.LoginAsync(new LoginRequest { Username = staff.Email, Password = "password", LoginType = "STAFF" });
        Assert.AreEqual(staff.StaffId, devices.Devices.Single().StaffId);
        Assert.IsNull(devices.Devices.Single().AppUserId);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = staff.Email, LoginType = "STAFF" });
        var reset = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = staff.Email, LoginType = "STAFF", Otp = sender.LastOtp });
        await service.ResetPasswordAsync(new ResetPasswordRequest { Email = staff.Email, LoginType = "STAFF", ResetToken = reset, NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" });
        Assert.IsFalse(staff.MustChangePassword);
        Assert.IsNotNull(devices.Devices.Single().RevokedAt);
        Assert.IsTrue(tokens.Tokens.All(t => t.StaffId == staff.StaffId && t.AppUserId == null && t.UsedAt != null));
    }

    [TestMethod]
    public async Task ReRegistration_BindsUpdatedPasswordToNewChallengeOnly()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var old = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        clock.Advance(TimeSpan.FromSeconds(60));
        var current = await service.InitiateRegistrationAsync(new RegisterRequest { Email = "new@example.com", Phone = "0918765432", FullName = "Actual Owner", Password = "An0ther!Pass" });
        Assert.AreNotEqual(old.ChallengeId, current.ChallengeId);
        Assert.AreEqual("hashed:An0ther!Pass", users.Added?.PasswordHash);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { Email = "new@example.com", Otp = sender.LastOtp, ChallengeId = old.ChallengeId }));
        Assert.AreEqual("pending", users.Added?.Status);
        Assert.AreEqual(0, tokens.Tokens.Last().AttemptCount);
        clock.Advance(TimeSpan.FromSeconds(60));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest { Email = "new@example.com", ChallengeId = old.ChallengeId }));
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { Email = "new@example.com", Otp = sender.LastOtp, ChallengeId = current.ChallengeId });
        Assert.AreEqual("active", users.Added?.Status);
        Assert.AreEqual("Actual Owner", users.Added?.FullName);
    }

    [TestMethod]
    public async Task ChangePassword_FiveWrongGuessesLockForFiveMinutes()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), timeProvider: clock);
        var request = new ChangePasswordRequest { OldPassword = "wrong", NewPassword = "Str0ng! Pass", ConfirmPassword = "Str0ng! Pass" };
        for (var i = 0; i < 4; i++)
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(user.AppUserId, "USER", request));
        await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.ChangePasswordAsync(user.AppUserId, "USER", request));
        clock.Advance(TimeSpan.FromMinutes(4));
        await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.ChangePasswordAsync(user.AppUserId, "USER", request));
        clock.Advance(TimeSpan.FromMinutes(1));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(user.AppUserId, "USER", request));
        Assert.AreEqual("hash", user.PasswordHash);
    }

    [TestMethod]
    public async Task ForgotPassword_FifthCodeUsableAndSuccessClearsSendLock()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var send = new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" };
        for (var i = 0; i < 5; i++) { await service.InitiateForgotPasswordAsync(send); clock.Advance(TimeSpan.FromMinutes(1)); }
        await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.InitiateForgotPasswordAsync(send));
        var reset = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = sender.LastOtp });
        await service.ResetPasswordAsync(new ResetPasswordRequest { Email = user.Email, LoginType = "USER", ResetToken = reset, NewPassword = " Str0ng! Pass ", ConfirmPassword = " Str0ng! Pass " });
        Assert.AreEqual("hashed: Str0ng! Pass ", user.PasswordHash);
        await service.InitiateForgotPasswordAsync(send);
    }

    [TestMethod]
    public async Task UnknownEmail_HasSameFiveSendLimitAndTenMinuteUnlock()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var send = new ForgotPasswordRequest { Email = "unknown@example.com", LoginType = "USER" };
        for (var i = 0; i < 5; i++) { await service.InitiateForgotPasswordAsync(send); clock.Advance(TimeSpan.FromMinutes(1)); }
        await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.InitiateForgotPasswordAsync(send));
        Assert.IsNull(sender.LastBody);
        clock.Advance(TimeSpan.FromMinutes(9));
        await service.InitiateForgotPasswordAsync(send);
    }

    [TestMethod]
    public void PasswordValidators_ShareRulesAndPreserveSpaces()
    {
        new RegisterRequestValidator().ValidateAndThrow(new RegisterRequest { FullName = "User", Email = "u@example.com", Phone = "0912345678", Password = " Aa1! xyz " });
        new ChangePasswordRequestValidator().ValidateAndThrow(new ChangePasswordRequest { OldPassword = "old", NewPassword = " Aa1! xyz ", ConfirmPassword = " Aa1! xyz " });
        new ResetPasswordRequestValidator().ValidateAndThrow(new ResetPasswordRequest { ResetToken = "token", NewPassword = " Aa1! xyz ", ConfirmPassword = " Aa1! xyz " });
        Assert.IsFalse(PasswordPolicy.IsStrong("Aa123456 "));
        Assert.IsFalse(PasswordPolicy.IsStrong("Aa1! x"));
    }

    [TestMethod]
    public async Task ForgotPassword_EmailDeliveryFailureKeepsGenericSuccess()
    {
        var user = EnabledUser();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), new EmailSenderStub { FailDelivery = true });
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
    }

    [TestMethod]
    [DataRow("USER")]
    [DataRow("STAFF")]
    public async Task PendingAccount_RequiresEmailOtpAndStrongPasswordBeforeActivation(string type)
    {
        var user = EnabledUser(); user.Status = "pending"; user.EmailVerifiedAt = null;
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = user.Email, FullName = "Staff", Position = "Dispatcher", Status = "pending", PasswordHash = "temporary", MustChangePassword = true };
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(type == "USER" ? user : null), new StaffRepositoryStub(type == "STAFF" ? staff : null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.LoginAsync(new LoginRequest { Username = user.Email, Password = "temporary", LoginType = type }));
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = type });
        Assert.AreEqual(6, sender.LastOtp.Length);
        var reset = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = type, Otp = sender.LastOtp });
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResetPasswordAsync(new ResetPasswordRequest { Email = user.Email, LoginType = type, ResetToken = reset, NewPassword = "weak", ConfirmPassword = "weak" }));
        await service.ResetPasswordAsync(new ResetPasswordRequest { Email = user.Email, LoginType = type, ResetToken = reset, NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" });
        Assert.AreEqual("active", type == "USER" ? user.Status : staff.Status);
        Assert.IsNotNull(type == "USER" ? user.EmailVerifiedAt : staff.EmailVerifiedAt);
        if (type == "STAFF") Assert.IsFalse(staff.MustChangePassword);
        await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(new ResetPasswordRequest { Email = user.Email, LoginType = type, ResetToken = reset, NewPassword = "Str0ng!Other", ConfirmPassword = "Str0ng!Other" }));
    }

    private static AuthService CreateService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IAuthTokenRepository tokenRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenProvider tokenProvider,
        EmailSenderStub? emailSender = null,
        TestTimeProvider? timeProvider = null,
        LoginDeviceRepositoryStub? devices = null, IGoogleIdentityVerifier? google = null) =>
        new(
            userRepository,
            staffRepository,
            tokenRepository,
            passwordHasher,
            tokenProvider,
            timeProvider ?? new TestTimeProvider(Now),
            new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            emailSender ?? new EmailSenderStub(),
            new LoginRequestValidator(),
            new RegisterRequestValidator(),
            new VerifyOtpRequestValidator(),
            new ChangePasswordRequestValidator(),
            new ResetPasswordRequestValidator(),
            devices ?? new LoginDeviceRepositoryStub(), new AuthUnitOfWorkStub(), CreateHasher(), googleIdentity: google);

    private sealed class GoogleVerifierStub(GoogleIdentity identity) : IGoogleIdentityVerifier
    {
        public Task<GoogleIdentity> VerifyAsync(string token, CancellationToken cancellationToken = default) => Task.FromResult(identity);
    }

    [TestMethod]
    public async Task GoogleLogin_ExistingEmailPreservesUserAndPassword()
    {
        var user = EnabledUser();
        var users = new UserRepositoryStub(user);
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Google Name", true, true)));
        var response = await service.GoogleLoginAsync(new() { IdToken = "verified-by-stub" });
        Assert.AreEqual(user.AppUserId, response.UserId);
        Assert.AreEqual("google-sub", user.GoogleSub);
        Assert.IsNotNull(user.PasswordHash);
        Assert.IsNull(users.Added);
    }

    [TestMethod]
    public async Task GoogleLogin_NewUserHasNoPasswordAndCannotRegisterAgain()
    {
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", "new@gmail.com", "New User", true, true)));
        var first = await service.GoogleLoginAsync(new() { IdToken = "verified-by-stub" });
        var second = await service.GoogleLoginAsync(new() { IdToken = "verified-by-stub" });
        Assert.AreEqual(first.UserId, second.UserId);
        Assert.IsNull(users.Added!.PasswordHash);
        var error = await Assert.ThrowsExactlyAsync<ConflictException>(() => service.InitiateRegistrationAsync(new()
        { Email = "new@gmail.com", FullName = "New User", Phone = "0901234567", Password = "StrongPass1!" }));
        StringAssert.Contains(error.Message, "Google");
    }

    [TestMethod]
    public async Task GoogleLogin_UnverifiedOrNonAuthoritativeEmailCannotLink()
    {
        foreach (var verified in new[] { true, false })
        {
            var user = EnabledUser();
            var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
                new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
                google: new GoogleVerifierStub(new("google-sub", user.Email, "Name", verified, false)));
            if (verified) await Assert.ThrowsExactlyAsync<ConflictException>(() => service.GoogleLoginAsync(new() { IdToken = "token" }));
            else await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() => service.GoogleLoginAsync(new() { IdToken = "token" }));
            Assert.IsNull(user.GoogleSub);
        }
    }

    [TestMethod]
    public async Task GoogleLogin_DisabledAccountCannotSignIn()
    {
        var user = EnabledUser();
        user.Status = "Locked";
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Name", true, true)));
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.GoogleLoginAsync(new() { IdToken = "token" }));
        Assert.IsNull(user.GoogleSub);
    }

    [TestMethod]
    public async Task GoogleLogin_ThirdPartyEmailCanLinkAfterPasswordVerification()
    {
        var user = EnabledUser();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Name", true, false)));
        var result = await service.GoogleLoginAsync(new() { IdToken = "token", ExistingPassword = "existing-password" });
        Assert.AreEqual(user.AppUserId, result.UserId);
        Assert.AreEqual("google-sub", user.GoogleSub);
    }

    [TestMethod]
    public async Task GoogleLogin_LinkedSubjectPreservesIdentityWhenGoogleEmailChanges()
    {
        var user = EnabledUser();
        user.GoogleSub = "google-sub";
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", "changed@gmail.com", "Name", true, true)));
        var result = await service.GoogleLoginAsync(new() { IdToken = "token" });
        Assert.AreEqual(user.AppUserId, result.UserId);
        Assert.AreEqual(user.Email, result.Email);
    }

    [TestMethod]
    public async Task PasswordStatusAndSetup_GoogleAccountAddsPasswordToSameUser()
    {
        var user = EnabledUser();
        user.PasswordHash = null;
        user.GoogleSub = "google-sub";
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), devices: devices);
        await service.ChangePasswordAsync(user.AppUserId, "USER", new() { NewPassword = "StrongPass1!", ConfirmPassword = "StrongPass1!" });
        Assert.AreEqual("hashed:StrongPass1!", user.PasswordHash);
        Assert.AreEqual("google-sub", user.GoogleSub);
        // A subsequent request cannot use the setup path once a password exists.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(user.AppUserId, "USER",
            new() { NewPassword = "AnotherPass1!", ConfirmPassword = "AnotherPass1!" }));
    }

    [TestMethod]
    public async Task PasswordSetup_RejectsMismatchedConfirmationAndDisabledAccount()
    {
        var user = EnabledUser();
        user.PasswordHash = null;
        user.GoogleSub = "google-sub";
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(user.AppUserId, "USER",
            new() { NewPassword = "StrongPass1!", ConfirmPassword = "WrongPass1!" }));
        Assert.IsNull(user.PasswordHash);
        user.Status = "Locked";
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.ChangePasswordAsync(user.AppUserId, "USER",
            new() { NewPassword = "StrongPass1!", ConfirmPassword = "StrongPass1!" }));
        Assert.IsNull(user.PasswordHash);
    }

    [TestMethod]
    [DataRow("Administrator")]
    [DataRow("Dispatcher")]
    [DataRow("MapModerator")]
    public async Task GoogleLogin_StaffPreservesIdentityRolePasswordAndCreatesStaffSession(string role)
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", FullName = "Stored Staff Name", Position = role, Status = "active", PasswordHash = "stored-hash" };
        var users = new UserRepositoryStub(null); var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(users, new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), devices: devices,
            google: new GoogleVerifierStub(new("staff-sub", staff.Email, "Google Name", true, true)));
        var result = await service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "verified-token" });
        Assert.AreEqual(staff.StaffId, result.UserId); Assert.AreEqual("STAFF", result.LoginType); Assert.AreEqual(role, result.Role);
        Assert.AreEqual("Stored Staff Name", staff.FullName); Assert.AreEqual("stored-hash", staff.PasswordHash); Assert.AreEqual("staff-sub", staff.GoogleSub);
        Assert.IsNull(users.Added); Assert.AreEqual(staff.StaffId, devices.Devices.Single().StaffId); Assert.IsNull(devices.Devices.Single().AppUserId);
        var refreshed = await service.RefreshTokenAsync(new() { RefreshToken = result.RefreshToken });
        Assert.AreEqual("STAFF", refreshed.LoginType); Assert.AreEqual(staff.StaffId, refreshed.UserId);
    }
    [TestMethod]
    public async Task GoogleLogin_StaffMustExistAndDoesNotCreateUserFallback()
    {
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", "unknown@gmail.com", "Name", true, true)));
        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" }));
        Assert.IsNull(users.Added);
    }
    [TestMethod]
    [DataRow("pending")]
    [DataRow("suspended")]
    [DataRow("deleted")]
    public async Task GoogleLogin_NonActiveStaffCannotLinkOrLogin(string status)
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Status = status };
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", staff.Email, "Name", true, true)));
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" }));
        Assert.IsNull(staff.GoogleSub);
    }
    [TestMethod]
    public async Task GoogleLogin_StaffThirdPartyEmailNeedsApplicationPasswordAndRejectsOtherSubject()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@example.com", Position = "Dispatcher", Status = "active", PasswordHash = "hash" };
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", staff.Email, "Name", true, false)));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" }));
        Assert.IsNull(staff.GoogleSub);
        var result = await service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token", ExistingPassword = "app-password" });
        Assert.AreEqual(staff.StaffId, result.UserId);
        staff.GoogleSub = "another-sub";
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token", ExistingPassword = "app-password" }));
    }
    [TestMethod]
    public async Task StaffEmailCannotBeRegisteredOrProvisionedAsGoogleUser()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Status = "active" }; var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", staff.Email, "Name", true, true)));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.InitiateRegistrationAsync(new() { Email = " STAFF@gmail.com ", FullName = "Name", Phone = "0912345678", Password = "StrongPass1!" }));
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.GoogleLoginAsync(new() { IdToken = "token" }));
        Assert.IsNull(users.Added);
    }
    [TestMethod]
    public async Task GoogleOnlyStaffCanSetFirstPasswordWithoutChangingIdentity()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Position = "Dispatcher", Status = "active", GoogleSub = "staff-sub" };
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));
        await service.ChangePasswordAsync(staff.StaffId, "STAFF", new() { NewPassword = "StrongPass1!", ConfirmPassword = "StrongPass1!" });
        Assert.AreEqual("hashed:StrongPass1!", staff.PasswordHash); Assert.AreEqual("staff-sub", staff.GoogleSub);
    }

    [TestMethod]
    public async Task GoogleLogin_LinkedStaffUsesStableSubjectAndRejectsInvalidDomain()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "original@example.com", GoogleSub = "staff-sub", Position = "Administrator", Status = "active" };
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", "changed@gmail.com", "Name", true, true)));
        var response = await service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" });
        Assert.AreEqual(staff.StaffId, response.UserId); Assert.AreEqual("original@example.com", staff.Email);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.GoogleLoginAsync(new() { LoginType = "ADMIN", IdToken = "token" }));
    }

    private sealed class UserRepositoryStub(AppUser? entity)
        : GenericRepositoryStub<AppUser>(entity), IUserRepository
    {
        public AppUser? Added { get; private set; }

        public override Task AddAsync(
            AppUser entityToAdd,
            CancellationToken cancellationToken = default)
        {
            Added = entityToAdd;
            return Task.CompletedTask;
        }

        public override Task<AppUser?> FirstOrDefaultAsync(Expression<Func<AppUser, bool>> predicate, CancellationToken cancellationToken = default) =>
            Added is not null && predicate.Compile()(Added) ? Task.FromResult<AppUser?>(Added) : base.FirstOrDefaultAsync(predicate, cancellationToken);

        public Task<IReadOnlyList<AppUser>> GetUsersAsync(string? role, string? status, string? search, bool? ekyc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AppUser>>([]);
        public IQueryable<AppUser> GetUsersQuery() => Array.Empty<AppUser>().AsQueryable();
        public Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
    }

    private sealed class StaffRepositoryStub(Staff? entity)
        : GenericRepositoryStub<Staff>(entity), IStaffRepository
    {
        public Task<IReadOnlyList<Staff>> GetStaffsAsync(string? role, string? status, string? search, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Staff>>([]);
        public IQueryable<Staff> GetStaffsQuery() => Array.Empty<Staff>().AsQueryable();
        public Task<Staff?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<Staff?>(null);
    }

    private sealed class AuthTokenRepositoryStub()
        : GenericRepositoryStub<AuthToken>(null), IAuthTokenRepository
    {
        public AuthToken? Existing { get; init; }
        public AuthToken? Added { get; private set; }
        public List<AuthToken> Tokens { get; } = [];

        public Task<AuthToken?> FindLatestAsync(Guid ownerId, bool isStaff, string purpose, CancellationToken cancellationToken = default) =>
            Task.FromResult(Tokens.Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId) && t.Purpose == purpose).OrderByDescending(t => t.CreatedAt).FirstOrDefault());
        public Task InvalidateAsync(Guid ownerId, bool isStaff, string purpose, DateTime now, CancellationToken cancellationToken = default)
        {
            foreach (var token in Tokens.Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId) && t.Purpose == purpose && t.UsedAt == null)) token.UsedAt = now;
            return Task.CompletedTask;
        }

        public override Task<AuthToken?> FirstOrDefaultAsync(
            Expression<Func<AuthToken, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Tokens.FirstOrDefault(predicate.Compile())
                ?? (Existing is not null && predicate.Compile()(Existing) ? Existing : null));

        public override Task AddAsync(
            AuthToken entity,
            CancellationToken cancellationToken = default)
        {
            Added = entity;
            Tokens.Add(entity);
            return Task.CompletedTask;
        }
    }

    private abstract class GenericRepositoryStub<TEntity>(TEntity? entity)
        : IGenericRepository<TEntity> where TEntity : class
    {
        public Task<(IReadOnlyList<TEntity> Items, int TotalCount)> GetPageAsync(
            Expression<Func<TEntity, bool>> predicate, Expression<Func<TEntity, object>> orderBy,
            int page, int pageSize, CancellationToken cancellationToken = default,
            params Expression<Func<TEntity, object>>[] includes) => throw new NotSupportedException();

        public int SaveChangesCallCount { get; private set; }

        public Task<TEntity?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<IReadOnlyList<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TEntity>>([]);

        public virtual Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                entity is not null && predicate.Compile()(entity)
                    ? entity
                    : null);

        public Task<bool> ExistsAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entity is not null && predicate.Compile()(entity));

        public Task<int> CountAsync(
            Expression<Func<TEntity, bool>>? predicate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entity is null ? 0 : 1);

        public virtual Task AddAsync(
            TEntity entityToAdd,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRangeAsync(
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Update(TEntity entityToUpdate) { }
        public void Delete(TEntity entityToDelete) { }
        public void DeleteRange(IEnumerable<TEntity> entities) { }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }

    private static VerificationTokenHasher CreateHasher() => new(
        Microsoft.Extensions.Options.Options.Create(new SOS.Shared.Options.JwtOptions { Key = new string('k', 32) }),
        new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());

    private sealed class AuthUnitOfWorkStub : IAuthUnitOfWork
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        public async Task<T> ExecuteAsync<T>(string key, Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken);
            try { await Task.Yield(); return await operation(cancellationToken); }
            finally { _gate.Release(); }
        }
    }

    private sealed class LoginDeviceRepositoryStub : GenericRepositoryStub<LoginDevice>, ILoginDeviceRepository
    {
        public LoginDeviceRepositoryStub() : base(null) { }
        public List<LoginDevice> Devices { get; } = [];
        public override Task AddAsync(LoginDevice entity, CancellationToken cancellationToken = default) { Devices.Add(entity); return Task.CompletedTask; }
        public override Task<LoginDevice?> FirstOrDefaultAsync(Expression<Func<LoginDevice, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(Devices.FirstOrDefault(predicate.Compile()));
        public Task<LoginDevice?> FindByRefreshHashAsync(string hash, CancellationToken cancellationToken = default) => Task.FromResult(Devices.FirstOrDefault(d => d.RefreshTokenHash == hash));
        public Task RevokeAllAsync(Guid ownerId, bool isStaff, DateTime now, CancellationToken cancellationToken = default)
        {
            foreach (var device in Devices.Where(d => (isStaff ? d.StaffId == ownerId : d.AppUserId == ownerId) && d.RevokedAt == null)) device.RevokedAt = now;
            return Task.CompletedTask;
        }
    }

    private sealed class PasswordHasherStub(bool verifyResult) : IPasswordHasher
    {
        public bool Verify(string password, string? passwordHash) => verifyResult;
        public string Hash(string password) => $"hashed:{password}";
    }

    private sealed class AccessTokenProviderStub(string token, DateTimeOffset expiresAt)
        : IAccessTokenProvider
    {
        public int CreateCallCount { get; private set; }
        public Guid LastSessionId { get; private set; }

        public IssuedAccessToken Create(
            Guid subjectId,
            string role,
            string loginType,
            string email, Guid sessionId)
        {
            LastSessionId = sessionId;
            CreateCallCount++;
            return new IssuedAccessToken(token, expiresAt.UtcDateTime);
        }
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _now = utcNow;
        public void Advance(TimeSpan duration) => _now += duration;
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class EmailSenderStub : IEmailSender
    {
        public bool FailDelivery { get; init; }
        public string? LastBody { get; private set; }

        public string LastOtp => System.Text.RegularExpressions.Regex.Match(LastBody ?? string.Empty, @"\d{6}").Value;

        public Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            if (FailDelivery) throw new InvalidOperationException("Failed to send email.");
            LastBody = body;
            return Task.CompletedTask;
        }
    }
}
