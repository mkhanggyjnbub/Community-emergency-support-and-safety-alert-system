using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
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
    [DataRow(false, DisplayName = "UT207_01_CompleteDeviceLoginAsync_EmailOtp_RevokesLatestSessionOnce")]
    [DataRow(true, DisplayName = "UT207_02_CompleteDeviceLoginAsync_EmailOtp_RevokesLatestSessionOnce")]
    public async Task NewMobileLogin_EmailOtpCompletesOnceAndRevokesOnlyLatestSession(bool useGoogle)
    {
        // Arrange: Chuẩn bị thiết bị mới và hai phiên cũ, có xác minh OTP.
        // Act: Gọi CompleteDeviceLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ phiên cũ mới nhất bị thu hồi và OTP chỉ dùng một lần.
        var user = EnabledUser();
        user.GoogleSub = "google-user";
        var devices = new LoginDeviceRepositoryStub();
        var first = AddMobileDevice(devices, user, "first", Now.AddDays(-2), Now.AddDays(2));
        var latest = AddMobileDevice(devices, user, "latest", Now.AddDays(-1), Now.AddDays(2));
        var email = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            emailSender: email, devices: devices, google: new GoogleVerifierStub(new("google-user", user.Email, user.FullName, true, true)),
            deviceChallenges: new DeviceLoginChallengeStoreStub());

        var required = await Assert.ThrowsExactlyAsync<DeviceLoginVerificationRequiredException>(() => useGoogle
            ? service.GoogleLoginAsync(new() { IdToken = "verified-by-stub", Platform = "android", DeviceIdentifier = "new" })
            : service.LoginAsync(MobileLogin(user.Email, "new")));
        var proof = new DeviceLoginProof(user.AppUserId, required.Verification.VerificationToken);

        Assert.HasCount(2, devices.Devices);
        Assert.IsNull(await service.GetPendingDeviceLoginAsync(user.AppUserId, first.LoginDeviceId, default));
        Assert.IsNotNull(await service.GetPendingDeviceLoginAsync(user.AppUserId, latest.LoginDeviceId, default));
        Assert.IsNull(await service.CompleteDeviceLoginAsync(proof, default));
        Assert.AreEqual(0, email.SendCallCount);

        await service.SendDeviceLoginOtpAsync(proof, default);
        Assert.AreEqual(user.Email, email.LastTo);
        var otp = email.LastOtp;
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.CompleteDeviceLoginAsync(proof with { Otp = "000000" }, default));
        Assert.IsNull(latest.RevokedAt);
        Assert.IsNotNull(await service.CompleteDeviceLoginAsync(proof with { Otp = otp }, default));

        Assert.HasCount(3, devices.Devices);
        Assert.IsNull(first.RevokedAt);
        Assert.IsNotNull(latest.RevokedAt);
        Assert.AreEqual(2, email.SendCallCount);
        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.CompleteDeviceLoginAsync(proof with { Otp = otp }, default));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "UT208_01_DecideDeviceLoginAsync_PreviousSession_ControlsNewDevice")]
    [DataRow(true, DisplayName = "UT208_02_DecideDeviceLoginAsync_PreviousSession_ControlsNewDevice")]
    public async Task NewMobileLogin_OnlyPreviousSessionCanApproveOrDecline(bool approve)
    {
        // Arrange: Chuẩn bị yêu cầu thiết bị mới đang chờ phiên trước phê duyệt.
        // Act: Gọi DecideDeviceLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh phiên lạ bị từ chối, kết quả của phiên trước được áp dụng.
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var previous = AddMobileDevice(devices, user, "previous", Now.AddDays(-1), Now.AddDays(2));
        var email = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            emailSender: email, devices: devices, deviceChallenges: new DeviceLoginChallengeStoreStub());
        var required = await Assert.ThrowsExactlyAsync<DeviceLoginVerificationRequiredException>(() =>
            service.LoginAsync(MobileLogin(user.Email, "new")));
        var pending = await service.GetPendingDeviceLoginAsync(user.AppUserId, previous.LoginDeviceId, default);
        Assert.IsNotNull(pending);
        var decision = new DeviceLoginDecision(pending.Id, approve);
        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.DecideDeviceLoginAsync(user.AppUserId, Guid.NewGuid(), decision, default));
        await service.DecideDeviceLoginAsync(user.AppUserId, previous.LoginDeviceId, decision, default);
        Assert.IsNull(previous.RevokedAt);

        var proof = new DeviceLoginProof(user.AppUserId, required.Verification.VerificationToken);
        if (approve)
        {
            Assert.IsNotNull(await service.CompleteDeviceLoginAsync(proof, default));
            Assert.IsNotNull(previous.RevokedAt);
            Assert.AreEqual(1, email.SendCallCount);
        }
        else
        {
            await Assert.ThrowsExactlyAsync<ConflictException>(() => service.SendDeviceLoginOtpAsync(proof, default));
            Assert.IsNull(previous.RevokedAt);
            Assert.HasCount(1, devices.Devices);
        }
    }

    [TestMethod]
    [DataRow(true, false, 1, DisplayName = "UT001_06_LoginAsync_NewOrReturningDevice_SendsExpectedEmailCount")]
    [DataRow(true, true, 0, DisplayName = "UT001_07_LoginAsync_NewOrReturningDevice_SendsExpectedEmailCount")]
    [DataRow(false, false, 1, DisplayName = "UT001_08_LoginAsync_NewOrReturningDevice_SendsExpectedEmailCount")]
    public async Task DirectMobileLogin_EmailsForNewOrExpiredDevice(bool known, bool active, int expectedEmails)
    {
        // Arrange: Chuẩn bị thiết bị mới, phiên cũ còn hạn hoặc phiên cũ đã hết hạn.
        // Act: Gọi LoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh đúng mã tài khoản và số email theo từng bộ dữ liệu.
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        if (known)
            AddMobileDevice(devices, user, "returning", Now.AddDays(-2), active ? Now.AddDays(1) : Now.AddDays(-1));
        var email = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            emailSender: email, devices: devices, deviceChallenges: new DeviceLoginChallengeStoreStub());

        var session = await service.LoginAsync(MobileLogin(user.Email, "returning"));
        Assert.AreEqual(user.AppUserId, session.UserId);
        Assert.AreEqual(expectedEmails, email.SendCallCount);
    }

    private static LoginRequest MobileLogin(string email, string deviceIdentifier) => new()
    {
        Username = email, Password = "valid-password", LoginType = "USER", Platform = "android",
        DeviceIdentifier = deviceIdentifier
    };

    private static LoginDevice AddMobileDevice(LoginDeviceRepositoryStub devices, AppUser user, string identifier,
        DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        var device = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId, Platform = "android", DeviceIdentifier = identifier,
            CreatedAt = createdAt.UtcDateTime, LastSeenAt = createdAt.UtcDateTime, ExpiresAt = expiresAt.UtcDateTime
        };
        devices.Devices.Add(device);
        return device;
    }

    /// <summary>
    /// Test Case ID: UT001-01. Chức năng: Đăng nhập tài khoản hệ thống.
    /// Mục đích: Xác minh token và phiên Android được tạo đúng khi thông tin hợp lệ.
    /// Điều kiện: Tài khoản Customer đang hoạt động và mật khẩu được xác thực.
    /// Kết quả mong đợi: Trả access/refresh token; lưu bản băm refresh token với hạn 90 ngày.
    /// Loại kiểm thử: Normal.
    /// </summary>
    [TestMethod]
    [TestCategory("UT001-01")]
    public async Task UT001_01_LoginAsync_ValidMobileCredentials_IssuesAndPersistsTokens()
    {
        // Arrange: Chuẩn bị Customer hợp lệ, bộ tạo token và kho phiên Android giả lập.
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
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)),
            devices: devices);

        // Act: Đăng nhập từ thiết bị Android đã định danh.
        var response = await service.LoginAsync(new LoginRequest
        {
            Username = user.Email,
            Password = "Correct@123",
            LoginType = AuthConstants.UserLoginType,
            Platform = "android",
            DeviceIdentifier = "device-001"
        });

        // Assert: Kiểm tra phản hồi, bản băm token và thời hạn phiên được lưu.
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
        Assert.IsFalse(string.IsNullOrWhiteSpace(response.RefreshToken));
        var session = devices.Devices.Single();
        Assert.AreEqual(user.AppUserId, session.AppUserId);
        Assert.AreEqual("android", session.Platform);
        Assert.AreEqual("device-001", session.DeviceIdentifier);
        Assert.AreEqual(CreateHasher().HashRandomToken(response.RefreshToken), session.RefreshTokenHash);
        Assert.AreNotEqual(response.RefreshToken, session.RefreshTokenHash);
        Assert.AreEqual(Now.AddDays(90).UtcDateTime, session.ExpiresAt);
    }

    /// <summary>
    /// Test Case ID: UT001-02. Chức năng: Đăng nhập tài khoản hệ thống.
    /// Mục đích: Xác minh mật khẩu sai không tạo phiên đăng nhập.
    /// Điều kiện: Customer đang hoạt động nhưng bộ xác thực từ chối mật khẩu.
    /// Kết quả mong đợi: Báo lỗi xác thực, không cấp token và không lưu thiết bị.
    /// Loại kiểm thử: Abnormal.
    /// </summary>
    [TestMethod]
    [TestCategory("UT001-02")]
    public async Task UT001_02_LoginAsync_InvalidPassword_RejectsWithoutIssuingSession()
    {
        // Arrange: Chuẩn bị tài khoản đang hoạt động và mật khẩu bị từ chối.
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
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            tokenRepository,
            new PasswordHasherStub(verifyResult: false),
            tokenProvider,
            devices: devices);

        // Act: Gửi yêu cầu đăng nhập với mật khẩu không chính xác.
        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = user.Email,
                Password = "Wrong@123",
                LoginType = AuthConstants.UserLoginType,
                Platform = "android",
                DeviceIdentifier = "device-001"
            }));

        // Assert: Không gọi bộ tạo token và không ghi token hoặc phiên thiết bị.
        Assert.AreEqual(0, tokenProvider.CreateCallCount);
        Assert.IsNull(tokenRepository.Added);
        Assert.IsEmpty(devices.Devices);
    }

    [TestMethod]
    [TestCategory("UT002-01")]
    public async Task UT002_01_ChangePasswordAsync_ValidCurrentPassword_HashesAndRevokesSessions()
    {
        // Mục đích: xác minh đổi mật khẩu với điều kiện mật khẩu cũ hợp lệ.
        // Arrange: mật khẩu cũ hợp lệ.
        // Act: đổi mật khẩu.
        // Assert: hash mới được lưu, phiên và token cũ bị vô hiệu.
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
        var tokenRepository = new AuthTokenRepositoryStub();
        tokenRepository.Tokens.AddRange(
        [
            new AuthToken
            {
                TokenId = Guid.NewGuid(), AppUserId = user.AppUserId,
                Purpose = AuthConstants.EmailVerificationPurpose, TokenHash = "email-token",
                CreatedAt = Now.UtcDateTime, ExpiresAt = Now.AddMinutes(5).UtcDateTime
            },
            new AuthToken
            {
                TokenId = Guid.NewGuid(), AppUserId = user.AppUserId,
                Purpose = AuthConstants.OtpPurpose, TokenHash = "otp-token",
                CreatedAt = Now.UtcDateTime, ExpiresAt = Now.AddMinutes(5).UtcDateTime
            },
            new AuthToken
            {
                TokenId = Guid.NewGuid(), AppUserId = user.AppUserId,
                Purpose = AuthConstants.PasswordResetPurpose, TokenHash = "reset-token",
                CreatedAt = Now.UtcDateTime, ExpiresAt = Now.AddMinutes(5).UtcDateTime
            }
        ]);
        var devices = new LoginDeviceRepositoryStub();
        var existingSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId,
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        var anotherUsersSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = Guid.NewGuid(),
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        devices.Devices.AddRange([existingSession, anotherUsersSession]);
        var passwordHasher = new PasswordHasherStub(verifyResult: true);
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            tokenRepository,
            passwordHasher,
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            devices: devices);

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
        Assert.AreEqual(1, passwordHasher.HashCallCount);
        Assert.AreEqual(1, devices.RevokeAllCallCount);
        Assert.AreEqual(Now.UtcDateTime, existingSession.RevokedAt);
        Assert.IsNull(anotherUsersSession.RevokedAt);
        Assert.AreEqual(3, tokenRepository.InvalidateCallCount);
        Assert.IsTrue(tokenRepository.Tokens.All(token => token.UsedAt == Now.UtcDateTime));
    }

    [TestMethod]
    [TestCategory("UT003-02")]
    public async Task UT003_02_LogoutAsync_ForeignDevice_RejectsWithoutRevocation()
    {
        // Mục đích: xác minh LogOut_ForeignDevice_RejectsWithoutRevocation khi ID phiên thuộc người dùng khác.
        // Arrange: ID phiên thuộc người dùng khác. Act: đăng xuất. Assert: từ chối và không thu hồi phiên nào.
        var actor = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var actorsSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = actor.AppUserId,
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        var foreignSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = Guid.NewGuid(),
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        devices.Devices.AddRange([actorsSession, foreignSession]);
        var service = CreateService(new UserRepositoryStub(actor), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.LogoutAsync(actor.AppUserId, "USER", foreignSession.LoginDeviceId));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.IsNull(actorsSession.RevokedAt);
        Assert.IsNull(foreignSession.RevokedAt);
    }

    [TestMethod]
    [TestCategory("UT003-03")]
    public async Task UT003_03_LogoutAsync_ExpiredOwnSession_RevokesAtCurrentTime()
    {
        // Mục đích: xác minh LogOut_ExpiredOwnSession_RevokesAtCurrentTime khi phiên của chính chủ vừa hết hạn.
        // Arrange: phiên của chính chủ vừa hết hạn. Act: đăng xuất. Assert: trả thành công và ghi thời điểm thu hồi.
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var devices = new LoginDeviceRepositoryStub();
        var expiredSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = user.AppUserId,
            ExpiresAt = Now.UtcDateTime,
            RevokedAt = null
        };
        devices.Devices.Add(expiredSession);
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)),
            timeProvider: clock,
            devices: devices);

        var response = await service.LogoutAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            expiredSession.LoginDeviceId);

        Assert.IsTrue(response.Success);
        Assert.AreEqual("Logout successful.", response.Message);
        Assert.AreEqual(Now.UtcDateTime, expiredSession.RevokedAt);
    }

    // UT004-01 (Normal): an active session belonging to the active user is accepted.
    [TestMethod]
    [TestCategory("UT004-01")]
    public async Task UT004_01_IsAccessTokenActiveAsync_IsAccessTokenActiveActiveUserSessionReturnsTrue_IsAccessTokenActiveActiveUserSessionReturnsTrue()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var devices = new LoginDeviceRepositoryStub();
        var session = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = user.AppUserId,
            ExpiresAt = Now.AddMinutes(1).UtcDateTime,
            RevokedAt = null
        };
        devices.Devices.Add(session);
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)),
            timeProvider: clock,
            devices: devices);

        var result = await service.IsAccessTokenActiveAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            session.LoginDeviceId);

        Assert.IsTrue(result);
        Assert.IsNull(session.RevokedAt);
    }

    // UT004-02 (Abnormal): a revoked session is rejected independently.
    [TestMethod]
    [TestCategory("UT004-02")]
    public async Task UT004_02_IsAccessTokenActiveAsync_IsAccessTokenActiveRevokedSessionReturnsFalse_IsAccessTokenActiveRevokedSessionReturnsFalse()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var devices = new LoginDeviceRepositoryStub();
        var session = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = user.AppUserId,
            ExpiresAt = Now.AddMinutes(1).UtcDateTime,
            RevokedAt = Now.AddMinutes(-1).UtcDateTime
        };
        devices.Devices.Add(session);
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)),
            timeProvider: clock,
            devices: devices);

        var result = await service.IsAccessTokenActiveAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            session.LoginDeviceId);

        Assert.IsFalse(result);
    }

    // UT004-03 (Abnormal): an expired session is rejected independently.
    [TestMethod]
    [TestCategory("UT004-03")]
    public async Task UT004_03_IsAccessTokenActiveAsync_IsAccessTokenActiveExpiredSessionReturnsFalse_IsAccessTokenActiveExpiredSessionReturnsFalse()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var devices = new LoginDeviceRepositoryStub();
        var session = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = user.AppUserId,
            ExpiresAt = Now.AddTicks(-1).UtcDateTime,
            RevokedAt = null
        };
        devices.Devices.Add(session);
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)),
            timeProvider: clock,
            devices: devices);

        var result = await service.IsAccessTokenActiveAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            session.LoginDeviceId);

        Assert.IsFalse(result);
    }

    // UT004-04 (Abnormal): a session owned by another user is rejected independently.
    [TestMethod]
    [TestCategory("UT004-04")]
    public async Task UT004_04_IsAccessTokenActiveAsync_IsAccessTokenActiveForeignSessionReturnsFalse_IsAccessTokenActiveForeignSessionReturnsFalse()
    {
        var user = EnabledUser();
        var userRepository = new UserRepositoryStub(user);
        var clock = new TestTimeProvider(Now);
        var devices = new LoginDeviceRepositoryStub();
        var foreignSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = Guid.NewGuid(),
            ExpiresAt = Now.AddMinutes(1).UtcDateTime,
            RevokedAt = null
        };
        devices.Devices.Add(foreignSession);
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)),
            timeProvider: clock,
            devices: devices);

        var result = await service.IsAccessTokenActiveAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            foreignSession.LoginDeviceId);

        Assert.IsFalse(result);
        Assert.AreEqual(0, userRepository.FirstOrDefaultCallCount);
    }

    // UT004-05 (Boundary): expiry is exclusive, so ExpiresAt == Now is inactive.
    [TestMethod]
    [TestCategory("UT004-05")]
    public async Task UT004_05_IsAccessTokenActiveAsync_IsAccessTokenActiveExpiresExactlyNowReturnsFalse_IsAccessTokenActiveExpiresExactlyNowReturnsFalse()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var devices = new LoginDeviceRepositoryStub();
        var session = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = user.AppUserId,
            ExpiresAt = Now.UtcDateTime,
            RevokedAt = null
        };
        devices.Devices.Add(session);
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)),
            timeProvider: clock,
            devices: devices);

        var result = await service.IsAccessTokenActiveAsync(
            user.AppUserId,
            AuthConstants.UserLoginType,
            session.LoginDeviceId);

        Assert.IsFalse(result);
    }

    /// <summary>
    /// Test Case ID: UT001-03. Chức năng: Đăng nhập tài khoản hệ thống.
    /// Mục đích: Xác minh tài khoản bị đình chỉ không thể đăng nhập dù mật khẩu đúng.
    /// Điều kiện: Customer có trạng thái suspended và bộ xác thực chấp nhận mật khẩu.
    /// Kết quả mong đợi: Báo AccountDisabledException; không cấp token hay tạo phiên.
    /// Loại kiểm thử: Abnormal.
    /// </summary>
    [TestMethod]
    [TestCategory("UT001-03")]
    public async Task UT001_03_LoginAsync_SuspendedAccount_RejectsWithoutIssuingSession()
    {
        // Arrange: Chuẩn bị tài khoản bị đình chỉ cùng mật khẩu đúng.
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "user@example.com",
            FullName = "Test User",
            UserType = "Customer",
            Status = "suspended",
            PasswordHash = "stored-hash"
        };
        var devices = new LoginDeviceRepositoryStub();
        var tokenProvider = new AccessTokenProviderStub("signed-token", Now.AddDays(7));
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            tokenProvider,
            devices: devices);

        // Act: Thử đăng nhập trên Android bằng tài khoản đã chuẩn bị.
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = user.Email,
                Password = "Correct@123",
                LoginType = AuthConstants.UserLoginType,
                Platform = "android",
                DeviceIdentifier = "device-001"
            }));
        // Assert: Không ghi phiên thiết bị và không tạo access token.
        Assert.IsEmpty(devices.Devices);
        Assert.AreEqual(0, tokenProvider.CreateCallCount);
    }

    [TestMethod]
    [DataRow(false, -1, true, DisplayName = "UT001_09_LoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(false, 0, false, DisplayName = "UT001_10_LoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(false, 1439, false, DisplayName = "UT001_11_LoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(false, 1440, true, DisplayName = "UT001_12_LoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(true, -1, true, DisplayName = "UT094_03_GoogleLoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(true, 0, false, DisplayName = "UT094_04_GoogleLoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(true, 1439, false, DisplayName = "UT094_05_GoogleLoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    [DataRow(true, 1440, true, DisplayName = "UT094_06_GoogleLoginAsync_SuspensionWindow_EnforcesBothBoundaries")]
    public async Task UserLogin_EnforcesScheduledSuspensionAtBothBoundaries(
        bool useGoogle, int minutesFromStart, bool allowed)
    {
        // Arrange: Chuẩn bị thời điểm sát đầu hoặc cuối khoảng đình chỉ.
        // Act: Gọi LoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ cấp phiên ngoài khoảng đình chỉ.
        var user = EnabledUser();
        user.GoogleSub = "google-sub";
        user.SuspendedFrom = Now.UtcDateTime;
        user.SuspendedUntil = Now.UtcDateTime.AddDays(1);
        var clock = new TestTimeProvider(Now.AddMinutes(minutesFromStart));
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(
            new UserRepositoryStub(user),
            new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true),
            new AccessTokenProviderStub("jwt", clock.GetUtcNow().AddMinutes(15)),
            timeProvider: clock,
            devices: devices,
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Name", true, true)));

        async Task SignInAsync()
        {
            var result = useGoogle
                ? await service.GoogleLoginAsync(new() { IdToken = "verified-by-stub" })
                : await service.LoginAsync(new()
                {
                    Username = user.Email,
                    Password = "correct-password",
                    LoginType = AuthConstants.UserLoginType
                });
            Assert.AreEqual(user.AppUserId, result.UserId);
        }

        if (allowed)
            await SignInAsync();
        else
            await Assert.ThrowsExactlyAsync<AccountDisabledException>(SignInAsync);

        Assert.HasCount(allowed ? 1 : 0, devices.Devices);
    }

    /// <summary>
    /// Test Case ID: UT001-04. Chức năng: Đăng nhập tài khoản hệ thống.
    /// Mục đích: Xác minh mật khẩu rỗng bị chặn trước khi tra cứu tài khoản.
    /// Điều kiện: Yêu cầu có email nhưng Password là chuỗi rỗng; BR-018.
    /// Kết quả mong đợi: Báo lỗi validation và không đọc kho USER hoặc STAFF.
    /// Loại kiểm thử: Abnormal.
    /// </summary>
    [TestMethod]
    [TestCategory("UT001-04")]
    public async Task UT001_04_LoginAsync_EmptyPassword_RejectsBeforeAccountLookup()
    {
        // Arrange: Chuẩn bị hai kho tài khoản giả và yêu cầu thiếu mật khẩu.
        var users = new UserRepositoryStub(null);
        var staffs = new StaffRepositoryStub(null);
        var service = CreateService(
            users,
            staffs,
            new AuthTokenRepositoryStub(),
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("signed-token", Now.AddDays(7)));

        // Act: Gửi yêu cầu đăng nhập không có mật khẩu.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.LoginAsync(new LoginRequest
            {
                Username = "user@example.com",
                Password = "",
                LoginType = "user"
            }));

        // Assert: Xác minh lỗi cụ thể và cả hai kho đều chưa được truy vấn.
        CollectionAssert.Contains(exception.Errors.ToArray(), "Password is required.");
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, staffs.FirstOrDefaultCallCount);
    }

    // UT007-01 (Normal): a valid OTP consumes the challenge and activates the pending account.
    [TestMethod]
    [TestCategory("UT007-01")]
    public async Task UT007_01_VerifyRegistrationOtpAsync_ValidOtp_ActivatesAndConsumesChallenge()
    {
        // Mục đích: xác minh RegisterAccount_ValidOtp_ActivatesAndConsumesChallenge khi OTP đúng cho tài khoản pending.
        // Arrange: OTP đúng cho tài khoản pending. Act: xác minh email. Assert: tài khoản active và token dùng đúng một lần.
        var clock = new TestTimeProvider(Now);
        var userRepository = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            tokens,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender,
            clock);

        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("New.User@Example.com "));
        clock.Advance(TimeSpan.FromMinutes(1));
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
        Assert.AreEqual(Now.AddMinutes(1).UtcDateTime, created.EmailVerifiedAt);
        Assert.AreEqual(Now.AddMinutes(1).UtcDateTime, created.UpdatedAt);
        var token = tokens.Tokens.Single();
        Assert.AreEqual(challenge.ChallengeId, token.TokenId);
        Assert.AreEqual(1, token.AttemptCount);
        Assert.AreEqual(Now.AddMinutes(1).UtcDateTime, token.UsedAt);
    }

    // UT005-02 (Abnormal): an already registered application email is rejected without side effects.
    [TestMethod]
    [TestCategory("UT005-02")]
    public async Task UT005_02_InitiateRegistrationAsync_DuplicateEmail_RejectsWithoutSideEffects()
    {
        // Mục đích: xác minh RegisterAccount_DuplicateEmail_RejectsWithoutSideEffects khi email đã có tài khoản.
        // Arrange: email đã có tài khoản. Act: gửi đăng ký. Assert: từ chối và không hash, tạo OTP hay gửi email.
        var existing = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "new.user@example.com",
            FullName = "Existing",
            UserType = "Customer",
            Status = "active"
        };
        var users = new UserRepositoryStub(existing);
        var tokens = new AuthTokenRepositoryStub();
        var passwordHasher = new PasswordHasherStub(verifyResult: true);
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            users,
            new StaffRepositoryStub(null),
            tokens,
            passwordHasher,
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com")));

        Assert.AreEqual("Email is already registered.", exception.Message);
        var retry = await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com")));
        Assert.AreEqual("Email is already registered.", retry.Message);
        Assert.IsNull(users.Added);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.IsNull(emailSender.LastTo);
        Assert.IsNull(emailSender.LastBody);
    }

    // UT005-03 (Boundary): a strong password at the exact eight-character minimum is accepted.
    [TestMethod]
    [TestCategory("UT005-03")]
    public async Task UT005_03_InitiateRegistrationAsync_MinimumStrongPassword_CreatesChallenge()
    {
        // Mục đích: xác minh RegisterAccount_MinimumStrongPassword_CreatesChallenge khi mật khẩu mạnh đúng tám ký tự.
        // Arrange: mật khẩu mạnh đúng tám ký tự. Act: gửi đăng ký. Assert: tạo challenge và tài khoản pending.
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var passwordHasher = new PasswordHasherStub(verifyResult: true);
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            users,
            new StaffRepositoryStub(null),
            tokens,
            passwordHasher,
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);

        var response = await service.InitiateRegistrationAsync(new RegisterRequest
        {
            FullName = "Boundary User",
            Phone = "0912345678",
            Email = "boundary@example.com",
            Password = "Aa1!aaaa"
        });

        Assert.AreEqual(8, "Aa1!aaaa".Length);
        Assert.AreNotEqual(Guid.Empty, response.ChallengeId);
        Assert.AreEqual(response.ChallengeId, tokens.Tokens.Single().TokenId);
        Assert.AreEqual("hashed:Aa1!aaaa", users.Added?.PasswordHash);
        Assert.AreEqual(AuthConstants.PendingStatus, users.Added?.Status);
        Assert.AreEqual(1, passwordHasher.HashCallCount);
        Assert.AreEqual("boundary@example.com", emailSender.LastTo);
        Assert.AreEqual(6, emailSender.LastOtp.Length);
    }

    // UT007-02 (Abnormal): one wrong OTP persists one failed attempt without activating the account.
    [TestMethod]
    [TestCategory("UT007-02")]
    public async Task UT007_02_VerifyRegistrationOtpAsync_VerifyRegistrationOtpWrongOtpIncrementsAttemptWithoutActivatingAccount_VerifyRegistrationOtpWrongOtpIncrementsAttemptWithoutActivatingAccount()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("unused", Now.AddDays(7)), sender);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com"));
        var token = tokens.Tokens.Single();
        var originalUpdatedAt = users.Added?.UpdatedAt;
        var wrongOtp = sender.LastOtp == "000000" ? "111111" : "000000";

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(
            new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new.user@example.com", Otp = wrongOtp }));

        Assert.AreEqual("Invalid OTP or too many invalid attempts.", exception.Message);
        Assert.AreEqual(1, token.AttemptCount);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(AuthConstants.PendingStatus, users.Added?.Status);
        Assert.IsNull(users.Added?.EmailVerifiedAt);
        Assert.AreEqual(originalUpdatedAt, users.Added?.UpdatedAt);
    }

    // UT007-03 (Boundary): the fifth wrong OTP consumes the challenge and blocks the correct OTP.
    [TestMethod]
    [TestCategory("UT007-03")]
    public async Task UT007_03_VerifyRegistrationOtpAsync_VerifyRegistrationOtpFifthWrongOtpConsumesChallenge_VerifyRegistrationOtpFifthWrongOtpConsumesChallenge()
    {
        var userRepository = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var emailSender = new EmailSenderStub();
        var service = CreateService(
            userRepository,
            new StaffRepositoryStub(null),
            tokens,
            new PasswordHasherStub(verifyResult: true),
            new AccessTokenProviderStub("unused", Now.AddDays(7)),
            emailSender);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com"));
        var wrongOtp = emailSender.LastOtp == "000000" ? "111111" : "000000";
        var attempt = new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new.user@example.com", Otp = wrongOtp };

        RequestValidationException? fifthException = null;
        for (var i = 0; i < 5; i++)
            fifthException = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                service.VerifyRegistrationOtpAsync(attempt));

        Assert.IsNotNull(fifthException);
        Assert.AreEqual("Invalid OTP or too many invalid attempts.", fifthException!.Message);
        var token = tokens.Tokens.Single();
        Assert.AreEqual(5, token.AttemptCount);
        Assert.AreEqual(Now.UtcDateTime, token.UsedAt);

        // Even the correct OTP no longer works once the attempt limit is exhausted.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            service.VerifyRegistrationOtpAsync(new VerifyOtpRequest
            {
                ChallengeId = challenge.ChallengeId,
                Email = "new.user@example.com",
                Otp = emailSender.LastOtp
            }));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(5, token.AttemptCount);
        Assert.AreEqual(Now.UtcDateTime, token.UsedAt);
        Assert.AreEqual(AuthConstants.PendingStatus, userRepository.Added?.Status);
        Assert.IsNull(userRepository.Added?.EmailVerifiedAt);
    }

    // UT007-04 (Boundary): ExpiresAt is exclusive, so a token expiring exactly now is rejected.
    [TestMethod]
    [TestCategory("UT007-04")]
    public async Task UT007_04_VerifyRegistrationOtpAsync_VerifyRegistrationOtpExpiresExactlyNowThrowsWithoutConsumingToken_VerifyRegistrationOtpExpiresExactlyNowThrowsWithoutConsumingToken()
    {
        var clock = new TestTimeProvider(Now);
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("unused", Now.AddDays(7)), sender, clock);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new.user@example.com"));
        var token = tokens.Tokens.Single();
        var originalUpdatedAt = users.Added?.UpdatedAt;
        clock.Advance(TimeSpan.FromMinutes(5));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(
            new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new.user@example.com", Otp = sender.LastOtp }));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(0, token.AttemptCount);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(AuthConstants.PendingStatus, users.Added?.Status);
        Assert.IsNull(users.Added?.EmailVerifiedAt);
        Assert.AreEqual(originalUpdatedAt, users.Added?.UpdatedAt);
    }

    // UT007-07 (Abnormal): an empty challenge is rejected before account or token lookup.
    [TestMethod]
    [TestCategory("UT007-06")]
    public async Task UT007_06_VerifyRegistrationOtpAsync_VerifyRegistrationOtpEmptyChallengeIdThrowsBeforeRepositoryLookup_VerifyRegistrationOtpEmptyChallengeIdThrowsBeforeRepositoryLookup()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("unused", Now.AddDays(7)), sender);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(
            new VerifyOtpRequest { ChallengeId = Guid.Empty, Email = "new.user@example.com", Otp = "123456" }));

        Assert.AreEqual("Please register again to obtain a verification challenge.", exception.Message);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
    }

    [TestMethod]
    [TestCategory("UT369-01")]
    public void UT369_01_Verify_MalformedHash_ReturnsFalse()
    {
        // Arrange: Chuẩn bị hash BCrypt sai định dạng.
        // Act: Gọi Verify với dữ liệu của từng trường hợp.
        // Assert: Xác minh bộ so khớp trả false.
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

    private static AuthToken AddResetToken(AuthTokenRepositoryStub tokens, Guid ownerId, bool isStaff,
        string rawToken, DateTime createdAt, DateTime expiresAt, DateTime? usedAt = null)
    {
        var token = new AuthToken
        {
            TokenId = Guid.NewGuid(),
            AppUserId = isStaff ? null : ownerId,
            StaffId = isStaff ? ownerId : null,
            Purpose = AuthConstants.PasswordResetPurpose,
            TokenHash = CreateHasher().HashRandomToken(rawToken),
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
            UsedAt = usedAt
        };
        tokens.Tokens.Add(token);
        return token;
    }

    private static LoginDevice AddRefreshSession(LoginDeviceRepositoryStub devices, Guid ownerId, bool isStaff,
        string rawRefreshToken, DateTime createdAt, DateTime expiresAt, DateTime? revokedAt = null)
    {
        var device = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(),
            AppUserId = isStaff ? null : ownerId,
            StaffId = isStaff ? ownerId : null,
            DeviceIdentifier = Guid.NewGuid().ToString("N"),
            Platform = "android",
            RefreshTokenHash = CreateHasher().HashRandomToken(rawRefreshToken),
            CreatedAt = createdAt,
            LastSeenAt = createdAt,
            ExpiresAt = expiresAt,
            RevokedAt = revokedAt
        };
        devices.Devices.Add(device);
        return device;
    }

    [TestMethod]
    [TestCategory("UT003-01")]
    public async Task UT003_01_LogoutAsync_RotatedCurrentSession_RevokesOnlyCurrentDevice()
    {
        // Mục đích: xác minh LogOut_RotatedCurrentSession_RevokesOnlyCurrentDevice khi hai thiết bị và token của thiết bị đầu đã rotate.
        // Arrange: hai thiết bị và token của thiết bị đầu đã rotate. Act: đăng xuất thiết bị đầu. Assert: phiên đầu bị thu hồi, thiết bị còn lại tiếp tục hoạt động.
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
        var response = await service.LogoutAsync(user.AppUserId, "USER", firstSession);
        Assert.IsTrue(response.Success);
        Assert.AreEqual("Logout successful.", response.Message);
        Assert.AreEqual(Now.UtcDateTime, devices.Devices[0].RevokedAt);
        Assert.IsNull(devices.Devices[1].RevokedAt);
        Assert.AreEqual("android", devices.Devices[0].Platform);
        Assert.AreEqual("phone-A", devices.Devices[0].DeviceIdentifier);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(64, devices.Devices[0].RefreshTokenHash.Length);
        await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = rotated.RefreshToken }));
        await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = second.RefreshToken });
    }

    [TestMethod]
    [TestCategory("UT002-02")]
    public async Task UT002_02_ChangePasswordAsync_WrongCurrentPassword_PreservesSession()
    {
        // Mục đích: xác minh đổi mật khẩu với điều kiện mật khẩu cũ không đúng.
        // Arrange: mật khẩu cũ không đúng.
        // Act: đổi mật khẩu.
        // Assert: báo lỗi và giữ mật khẩu, phiên, token cũ.
        var user = EnabledUser();
        var originalUpdatedAt = user.UpdatedAt;
        var userRepository = new UserRepositoryStub(user);
        var tokens = new AuthTokenRepositoryStub();
        tokens.Tokens.Add(new AuthToken
        {
            TokenId = Guid.NewGuid(), AppUserId = user.AppUserId,
            Purpose = AuthConstants.PasswordResetPurpose, TokenHash = "reset-token",
            CreatedAt = Now.UtcDateTime, ExpiresAt = Now.AddMinutes(5).UtcDateTime
        });
        var devices = new LoginDeviceRepositoryStub();
        var existingSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId,
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        devices.Devices.Add(existingSession);
        var passwordHasher = new PasswordHasherStub(false);
        var service = CreateService(userRepository, new StaffRepositoryStub(null), tokens,
            passwordHasher, new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(
            user.AppUserId, "USER", new ChangePasswordRequest
            { OldPassword = "wrong", NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" }));

        Assert.AreEqual("The current password is invalid.", exception.Message);
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.AreEqual(originalUpdatedAt, user.UpdatedAt);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.IsNull(existingSession.RevokedAt);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.IsNull(tokens.Tokens.Single().UsedAt);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    [TestMethod]
    [TestCategory("UT002-03")]
    public async Task UT002_03_ChangePasswordAsync_EmptyUserId_RejectsBeforeLookup()
    {
        // Mục đích: xác minh đổi mật khẩu với điều kiện ID người dùng rỗng.
        // Arrange: ID người dùng rỗng.
        // Act: đổi mật khẩu.
        // Assert: báo lỗi trước mọi truy vấn và thao tác hash.
        var userRepository = new UserRepositoryStub(EnabledUser());
        var staffRepository = new StaffRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(userRepository, staffRepository, tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.ChangePasswordAsync(
            Guid.Empty, "USER", new ChangePasswordRequest
            { OldPassword = "old", NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" }));

        Assert.AreEqual("userId", exception.ParamName);
        Assert.AreEqual(0, userRepository.FirstOrDefaultCallCount);
        Assert.AreEqual(0, staffRepository.FirstOrDefaultCallCount);
        Assert.AreEqual(0, passwordHasher.VerifyCallCount);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    [TestMethod]
    [TestCategory("UT002-04")]
    public async Task UT002_04_ChangePasswordAsync_MultipleDevices_RevokesAllSessions()
    {
        // Mục đích: xác minh đổi mật khẩu với điều kiện người dùng đăng nhập trên nhiều thiết bị.
        // Arrange: người dùng đăng nhập trên nhiều thiết bị.
        // Act: đổi mật khẩu.
        // Assert: mọi phiên bị thu hồi và refresh token cũ bị từ chối.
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
    [TestCategory("UT001-05")]
    public async Task UT001_05_LoginAsync_LoginNormalizesEmailAndLimitsAccountAttempts_LoginNormalizesEmailAndLimitsAccountAttempts()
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

    // UT008-01 (Normal): an eligible user receives a hashed password-reset OTP and prior reset artifacts are invalidated.
    [TestMethod]
    [TestCategory("UT008-01")]
    public async Task UT008_01_InitiateForgotPasswordAsync_EligibleUser_SendsHashedOtp()
    {
        // Mục đích: xác minh ForgotPassword_EligibleUser_SendsHashedOtp khi Customer hợp lệ có token cũ.
        // Arrange: Customer hợp lệ có token cũ. Act: yêu cầu khôi phục. Assert: OTP mới được hash và token cũ bị vô hiệu.
        var user = EnabledUser();
        var originalStatus = user.Status;
        var originalPasswordHash = user.PasswordHash;
        var originalUpdatedAt = user.UpdatedAt;
        var tokens = new AuthTokenRepositoryStub();
        var oldOtp = new AuthToken
        {
            TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = AuthConstants.OtpPurpose,
            TokenHash = "old-otp", CreatedAt = Now.AddMinutes(-2).UtcDateTime, ExpiresAt = Now.AddMinutes(3).UtcDateTime
        };
        var oldReset = new AuthToken
        {
            TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = AuthConstants.PasswordResetPurpose,
            TokenHash = "old-reset", CreatedAt = Now.AddMinutes(-2).UtcDateTime, ExpiresAt = Now.AddMinutes(13).UtcDateTime
        };
        tokens.Tokens.AddRange([oldOtp, oldReset]);
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest
        {
            Email = " USER@example.com ",
            LoginType = "user"
        });

        var otp = tokens.Tokens.Single(t => t.Purpose == AuthConstants.OtpPurpose && t.UsedAt == null);
        Assert.AreEqual(user.AppUserId, otp.AppUserId);
        Assert.IsNull(otp.StaffId);
        Assert.AreEqual(Now.UtcDateTime, otp.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(5).UtcDateTime, otp.ExpiresAt);
        Assert.AreEqual(0, otp.AttemptCount);
        Assert.AreEqual(CreateHasher().HashOtp(otp.TokenId, otp.Purpose, sender.LastOtp), otp.TokenHash);
        Assert.AreEqual(64, otp.TokenHash.Length);
        Assert.AreEqual(Now.UtcDateTime, oldOtp.UsedAt);
        Assert.AreEqual(Now.UtcDateTime, oldReset.UsedAt);
        Assert.AreEqual("user@example.com", sender.LastTo);
        Assert.AreEqual("SOS SAFETY - Password Reset Verification Code", sender.LastSubject);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(1, sender.SendCallCount);
        Assert.AreEqual(originalStatus, user.Status);
        Assert.AreEqual(originalPasswordHash, user.PasswordHash);
        Assert.AreEqual(originalUpdatedAt, user.UpdatedAt);
    }

    // UT008-02 (Normal): STAFF uses the staff owner field and the same five-minute hashed OTP workflow.
    [TestMethod]
    [TestCategory("UT008-02")]
    public async Task UT008_02_InitiateForgotPasswordAsync_EligibleStaff_SendsOwnedHashedOtp()
    {
        // Mục đích: xác minh ForgotPassword_EligibleStaff_SendsOwnedHashedOtp khi Staff hợp lệ.
        // Arrange: Staff hợp lệ. Act: yêu cầu khôi phục. Assert: OTP mới thuộc Staff và email được gửi.
        var staff = new Staff
        {
            StaffId = Guid.NewGuid(), Email = "staff@example.com", FullName = "Staff",
            Position = "Dispatcher", Status = AuthConstants.ActiveStatus, PasswordHash = "staff-hash"
        };
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest
        {
            Email = " STAFF@example.com ",
            LoginType = "staff"
        });

        var otp = tokens.Tokens.Single();
        Assert.AreEqual(staff.StaffId, otp.StaffId);
        Assert.IsNull(otp.AppUserId);
        Assert.AreEqual(AuthConstants.OtpPurpose, otp.Purpose);
        Assert.AreEqual(Now.UtcDateTime, otp.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(5).UtcDateTime, otp.ExpiresAt);
        Assert.AreEqual(CreateHasher().HashOtp(otp.TokenId, otp.Purpose, sender.LastOtp), otp.TokenHash);
        Assert.AreEqual("staff@example.com", sender.LastTo);
        Assert.AreEqual("SOS SAFETY - Password Reset Verification Code", sender.LastSubject);
        Assert.AreEqual(1, sender.SendCallCount);
        Assert.AreEqual(AuthConstants.ActiveStatus, staff.Status);
        Assert.AreEqual("staff-hash", staff.PasswordHash);
    }

    // UT008-04 (Abnormal): an ineligible owner returns the same generic success without token or email side effects.
    [TestMethod]
    [TestCategory("UT008-04")]
    public async Task UT008_04_InitiateForgotPasswordAsync_InitiateForgotPasswordSuspendedUserReturnsWithoutTokenOrEmail_InitiateForgotPasswordSuspendedUserReturnsWithoutTokenOrEmail()
    {
        var user = EnabledUser();
        user.Status = "suspended";
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });

        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
        Assert.AreEqual(0, sender.SendAttemptCount);
        Assert.AreEqual("suspended", user.Status);
        Assert.AreEqual("hash", user.PasswordHash);
    }

    // UT008-05 (Boundary): persisted cooldown suppresses a resend at 59 seconds even with a fresh memory cache.
    [TestMethod]
    [TestCategory("UT008-05")]
    public async Task UT008_05_InitiateForgotPasswordAsync_InitiateForgotPasswordOneSecondBeforePersistentCooldownReturnsWithoutChanges_InitiateForgotPasswordOneSecondBeforePersistentCooldownReturnsWithoutChanges()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var token = tokens.Tokens.Single();
        var originalHash = token.TokenHash;
        var originalCreatedAt = token.CreatedAt;
        var originalExpiresAt = token.ExpiresAt;
        var restarted = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);
        clock.Advance(TimeSpan.FromSeconds(59));

        await restarted.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });

        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(originalHash, token.TokenHash);
        Assert.AreEqual(originalCreatedAt, token.CreatedAt);
        Assert.AreEqual(originalExpiresAt, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(1, sender.SendCallCount);
    }

    // UT008-07 (Abnormal): an unsupported login type is rejected before repository and email operations.
    [TestMethod]
    [TestCategory("UT008-06")]
    public async Task UT008_06_InitiateForgotPasswordAsync_InitiateForgotPasswordUnsupportedLoginTypeThrowsBeforeRepositoryLookup_InitiateForgotPasswordUnsupportedLoginTypeThrowsBeforeRepositoryLookup()
    {
        var users = new UserRepositoryStub(null);
        var staffs = new StaffRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, staffs, tokens, new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.InitiateForgotPasswordAsync(
            new ForgotPasswordRequest { Email = "user@example.com", LoginType = "ADMIN" }));

        Assert.AreEqual("Unsupported login type.", exception.Message);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, staffs.FirstOrDefaultCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
    }

    // UT008-09 (Abnormal): malformed email is rejected before rate-limit reservation or repository lookup.
    [TestMethod]
    [TestCategory("UT008-08")]
    public async Task UT008_08_InitiateForgotPasswordAsync_InitiateForgotPasswordInvalidEmailThrowsBeforeRepositoryLookup_InitiateForgotPasswordInvalidEmailThrowsBeforeRepositoryLookup()
    {
        var users = new UserRepositoryStub(null);
        var staffs = new StaffRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, staffs, tokens, new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.InitiateForgotPasswordAsync(
            new ForgotPasswordRequest { Email = "not-an-email", LoginType = "USER" }));

        Assert.AreEqual("Email is not valid.", exception.Message);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, staffs.FirstOrDefaultCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
    }

    // UT009-04 (Boundary): the fifth wrong OTP consumes the challenge and blocks the correct OTP.
    [TestMethod]
    [TestCategory("UT009-05")]
    public async Task UT009_05_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpFifthWrongOtpConsumesChallenge_VerifyForgotPasswordOtpFifthWrongOtpConsumesChallenge()
    {
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(EnabledUser()), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = "USER@example.com", LoginType = "USER" });
        var otp = tokens.Tokens.Single();
        var wrongOtp = sender.LastOtp == "000000" ? "111111" : "000000";
        RequestValidationException? fifthException = null;
        for (var attempt = 0; attempt < 5; attempt++)
            fifthException = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
                new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = wrongOtp }));
        Assert.IsNotNull(fifthException);
        Assert.AreEqual("Invalid OTP or too many invalid attempts.", fifthException!.Message);
        Assert.AreEqual(5, otp.AttemptCount);
        Assert.AreEqual(Now.UtcDateTime, otp.UsedAt);
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = sender.LastOtp }));
        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(5, otp.AttemptCount);
        Assert.AreEqual(Now.UtcDateTime, otp.UsedAt);
        Assert.IsFalse(tokens.Tokens.Any(t => t.Purpose == AuthConstants.PasswordResetPurpose));
    }

    // UT010-01 (Normal): a valid USER reset updates the password, consumes tokens, and revokes only that user's sessions.
    [TestMethod]
    [TestCategory("UT010-01")]
    public async Task UT010_01_ResetPasswordAsync_ValidResetToken_UpdatesPasswordAndRevokesSessions()
    {
        // Mục đích: xác minh ForgotPassword_ValidResetToken_UpdatesPasswordAndRevokesSessions khi OTP và reset token đúng của Customer.
        // Arrange: OTP và reset token đúng của Customer. Act: đặt mật khẩu mới. Assert: hash mới được lưu, token dùng một lần và chỉ phiên của chủ bị thu hồi.
        var user = EnabledUser();
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var ownerSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId,
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        var foreignSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = Guid.NewGuid(),
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        devices.Devices.AddRange([ownerSession, foreignSession]);
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            passwordHasher, new AccessTokenProviderStub("access", Now.AddDays(1)), sender, devices: devices);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var resetToken = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest
        { Email = " USER@example.com ", LoginType = "USER", Otp = sender.LastOtp });
        var resetRecord = tokens.Tokens.Single(t => t.Purpose == AuthConstants.PasswordResetPurpose);
        var invalidationCount = tokens.InvalidateCallCount;
        var request = new ResetPasswordRequest
        {
            Email = " User@Example.com ", LoginType = "USER", ResetToken = resetToken,
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass"
        };

        await service.ResetPasswordAsync(request);

        Assert.AreEqual("hashed:Str0ng!Pass", user.PasswordHash);
        Assert.AreEqual(Now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(Now.UtcDateTime, user.EmailVerifiedAt);
        Assert.AreEqual(AuthConstants.ActiveStatus, user.Status);
        Assert.AreEqual(1, passwordHasher.HashCallCount);
        Assert.AreEqual(Now.UtcDateTime, resetRecord.UsedAt);
        Assert.AreEqual(1, devices.RevokeAllCallCount);
        Assert.AreEqual(Now.UtcDateTime, ownerSession.RevokedAt);
        Assert.IsNull(foreignSession.RevokedAt);
        Assert.AreEqual(invalidationCount + 3, tokens.InvalidateCallCount);
        CollectionAssert.AreEqual(
            new[] { AuthConstants.EmailVerificationPurpose, AuthConstants.OtpPurpose, AuthConstants.PasswordResetPurpose },
            tokens.InvalidatedPurposes.TakeLast(3).ToArray());
    }

    // UT010-03 (Abnormal): a weak password is rejected before account, token, or session operations.
    [TestMethod]
    [TestCategory("UT010-03")]
    public async Task UT010_03_ResetPasswordAsync_ResetPasswordWeakPasswordThrowsWithoutSideEffects_ResetPasswordWeakPasswordThrowsWithoutSideEffects()
    {
        var user = EnabledUser();
        var users = new UserRepositoryStub(user);
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, user.AppUserId, false, "reset-token", Now.UtcDateTime, Now.AddMinutes(15).UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "aaaaaaaa", ConfirmPassword = "aaaaaaaa"
        }));

        CollectionAssert.Contains(exception.Errors.ToArray(), PasswordPolicy.RequirementMessage);
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    // UT010-04 (Abnormal): mismatched password confirmation is rejected before side effects.
    [TestMethod]
    [TestCategory("UT010-04")]
    public async Task UT010_04_ResetPasswordAsync_ResetPasswordMismatchedConfirmationThrowsWithoutSideEffects_ResetPasswordMismatchedConfirmationThrowsWithoutSideEffects()
    {
        var user = EnabledUser();
        var users = new UserRepositoryStub(user);
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, user.AppUserId, false, "reset-token", Now.UtcDateTime, Now.AddMinutes(15).UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Different1!"
        }));

        CollectionAssert.Contains(exception.Errors.ToArray(), "Password confirmation does not match.");
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    // UT010-05 (Abnormal): an unknown reset token is rejected without password or session changes.
    [TestMethod]
    [TestCategory("UT010-05")]
    public async Task UT010_05_ResetPasswordAsync_ResetPasswordUnknownTokenThrowsWithoutSideEffects_ResetPasswordUnknownTokenThrowsWithoutSideEffects()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var session = new LoginDevice { LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId, ExpiresAt = Now.AddDays(1).UtcDateTime };
        devices.Devices.Add(session);
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "unknown-token",
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass"
        }));

        Assert.AreEqual("Password reset session expired or was already used. Please request a new OTP.", exception.Message);
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    // UT010-06 (Abnormal): a consumed reset token cannot be reused.
    [TestMethod]
    [TestCategory("UT010-06")]
    public async Task UT010_06_ResetPasswordAsync_ResetPasswordConsumedTokenCannotBeReused_ResetPasswordConsumedTokenCannotBeReused()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, user.AppUserId, false, "reset-token", Now.UtcDateTime, Now.AddMinutes(15).UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);
        var request = new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass"
        };
        await service.ResetPasswordAsync(request);
        var passwordHash = user.PasswordHash;
        var usedAt = token.UsedAt;
        var hashCalls = passwordHasher.HashCallCount;
        var revokeCalls = devices.RevokeAllCallCount;
        var invalidateCalls = tokens.InvalidateCallCount;

        var exception = await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(request));

        Assert.AreEqual("Password reset session expired or was already used. Please request a new OTP.", exception.Message);
        Assert.AreEqual(passwordHash, user.PasswordHash);
        Assert.AreEqual(usedAt, token.UsedAt);
        Assert.AreEqual(hashCalls, passwordHasher.HashCallCount);
        Assert.AreEqual(revokeCalls, devices.RevokeAllCallCount);
        Assert.AreEqual(invalidateCalls, tokens.InvalidateCallCount);
    }

    // UT010-07 (Abnormal): a reset token owned by another account is rejected.
    [TestMethod]
    [TestCategory("UT010-07")]
    public async Task UT010_07_ResetPasswordAsync_ResetPasswordForeignOwnersTokenThrowsWithoutSideEffects_ResetPasswordForeignOwnersTokenThrowsWithoutSideEffects()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, Guid.NewGuid(), false, "reset-token", Now.UtcDateTime, Now.AddMinutes(15).UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass"
        }));

        Assert.AreEqual("Password reset session expired or was already used. Please request a new OTP.", exception.Message);
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    // UT010-08 (Boundary): ExpiresAt is exclusive, so a reset token expiring exactly now is rejected.
    [TestMethod]
    [TestCategory("UT010-08")]
    public async Task UT010_08_ResetPasswordAsync_ResetPasswordTokenExpiresExactlyNowThrowsWithoutSideEffects_ResetPasswordTokenExpiresExactlyNowThrowsWithoutSideEffects()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, user.AppUserId, false, "reset-token", Now.AddMinutes(-15).UtcDateTime, Now.UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), timeProvider: new TestTimeProvider(Now), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass"
        }));

        Assert.AreEqual("Password reset session expired or was already used. Please request a new OTP.", exception.Message);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    // UT010-09 (Boundary): a strong password at the exact eight-character minimum is accepted.
    [TestMethod]
    [TestCategory("UT010-09")]
    public async Task UT010_09_ResetPasswordAsync_ResetPasswordMinimumLengthStrongPasswordSucceeds_ResetPasswordMinimumLengthStrongPasswordSucceeds()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, user.AppUserId, false, "reset-token", Now.UtcDateTime, Now.AddMinutes(15).UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var session = new LoginDevice { LoginDeviceId = Guid.NewGuid(), AppUserId = user.AppUserId, ExpiresAt = Now.AddDays(1).UtcDateTime };
        devices.Devices.Add(session);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true),
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        await service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "Aa1!aaaa", ConfirmPassword = "Aa1!aaaa"
        });

        Assert.AreEqual(8, "Aa1!aaaa".Length);
        Assert.AreEqual("hashed:Aa1!aaaa", user.PasswordHash);
        Assert.AreEqual(Now.UtcDateTime, token.UsedAt);
        Assert.AreEqual(Now.UtcDateTime, session.RevokedAt);
        Assert.AreEqual(Now.UtcDateTime, user.EmailVerifiedAt);
        Assert.AreEqual(AuthConstants.ActiveStatus, user.Status);
    }

    // UT010-10 (Abnormal): an ineligible account is rejected before token consumption.
    [TestMethod]
    [TestCategory("UT010-10")]
    public async Task UT010_10_ResetPasswordAsync_ResetPasswordSuspendedAccountThrowsWithoutSideEffects_ResetPasswordSuspendedAccountThrowsWithoutSideEffects()
    {
        var user = EnabledUser();
        user.Status = "suspended";
        var tokens = new AuthTokenRepositoryStub();
        var token = AddResetToken(tokens, user.AppUserId, false, "reset-token", Now.UtcDateTime, Now.AddMinutes(15).UtcDateTime);
        var devices = new LoginDeviceRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, passwordHasher,
            new AccessTokenProviderStub("access", Now.AddDays(1)), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => service.ResetPasswordAsync(new ResetPasswordRequest
        {
            Email = user.Email, LoginType = "USER", ResetToken = "reset-token",
            NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass"
        }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual("hash", user.PasswordHash);
        Assert.AreEqual("suspended", user.Status);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, devices.RevokeAllCallCount);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
    }

    // UT006-02 (Abnormal): resend before the 60-second cooldown is rejected without side effects.
    [TestMethod]
    [TestCategory("UT006-02")]
    public async Task UT006_02_ResendRegistrationOtpAsync_ResendRegistrationOtpBeforeCooldownThrowsRateLimitWithoutChanges_ResendRegistrationOtpBeforeCooldownThrowsRateLimitWithoutChanges()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        var token = tokens.Tokens.Single();
        var originalHash = token.TokenHash;
        var originalCreatedAt = token.CreatedAt;
        var originalExpiresAt = token.ExpiresAt;
        var originalBody = sender.LastBody;

        var exception = await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com" }));

        Assert.AreEqual(60, exception.RetryAfterSeconds);
        Assert.AreEqual(originalHash, token.TokenHash);
        Assert.AreEqual(originalCreatedAt, token.CreatedAt);
        Assert.AreEqual(originalExpiresAt, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, token.AttemptCount);
        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(1, sender.SendCallCount);
        Assert.AreEqual(originalBody, sender.LastBody);
        Assert.AreEqual("hashed:Str0ng!Pass", users.Added?.PasswordHash);
        Assert.AreEqual("0918765432", users.Added?.PhoneNumber);
    }

    // UT006-03 (Boundary): exactly 60 seconds satisfies both cooldown comparisons.
    [TestMethod]
    [TestCategory("UT006-03")]
    public async Task UT006_03_ResendRegistrationOtpAsync_ResendRegistrationOtpAtExactCooldownBoundaryRefreshesExistingChallenge_ResendRegistrationOtpAtExactCooldownBoundaryRefreshesExistingChallenge()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);
        var original = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        var token = tokens.Tokens.Single();
        token.AttemptCount = 4;
        clock.Advance(TimeSpan.FromSeconds(60));

        var response = await service.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest
        {
            ChallengeId = original.ChallengeId,
            Email = "NEW@example.com"
        });

        Assert.AreEqual(original.ChallengeId, response.ChallengeId);
        Assert.AreSame(token, tokens.Tokens.Single());
        Assert.AreEqual(clock.GetUtcNow().UtcDateTime, token.CreatedAt);
        Assert.AreEqual(clock.GetUtcNow().AddMinutes(5).UtcDateTime, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, token.AttemptCount);
        Assert.AreEqual(CreateHasher().HashOtp(token.TokenId, token.Purpose, sender.LastOtp), token.TokenHash);
        Assert.AreEqual(2, sender.SendCallCount);
        Assert.AreEqual("new@example.com", sender.LastTo);
        Assert.AreEqual("SOS SAFETY - Verification Code", sender.LastSubject);
        Assert.AreEqual(6, sender.LastOtp.Length);
    }

    // UT006-05 (Boundary): the persisted token enforces cooldown even when the in-memory limiter is cold.
    [TestMethod]
    [TestCategory("UT006-04")]
    public async Task UT006_04_ResendRegistrationOtpAsync_ResendRegistrationOtpOneSecondBeforePersistentCooldownBoundaryThrowsRateLimit_ResendRegistrationOtpOneSecondBeforePersistentCooldownBoundaryThrowsRateLimit()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        var token = tokens.Tokens.Single();
        var originalHash = token.TokenHash;
        var originalCreatedAt = token.CreatedAt;
        var originalExpiresAt = token.ExpiresAt;
        var originalBody = sender.LastBody;
        var restarted = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);
        clock.Advance(TimeSpan.FromSeconds(59));

        var exception = await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => restarted.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com" }));

        Assert.AreEqual(1, exception.RetryAfterSeconds);
        Assert.AreEqual(originalHash, token.TokenHash);
        Assert.AreEqual(originalCreatedAt, token.CreatedAt);
        Assert.AreEqual(originalExpiresAt, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, token.AttemptCount);
        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(1, sender.SendCallCount);
        Assert.AreEqual(originalBody, sender.LastBody);
        // A rejected retry at second 59 must not create another 60-second window.
        clock.Advance(TimeSpan.FromSeconds(1));
        await restarted.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest
        {
            ChallengeId = challenge.ChallengeId, Email = "new@example.com"
        });
        Assert.AreEqual(2, sender.SendCallCount);
    }

    // UT006-06 (Abnormal): an empty challenge is rejected before any repository or email dependency is used.
    [TestMethod]
    [TestCategory("UT006-05")]
    public async Task UT006_05_ResendRegistrationOtpAsync_ResendRegistrationOtpEmptyChallengeIdThrowsBeforeRepositoryLookup_ResendRegistrationOtpEmptyChallengeIdThrowsBeforeRepositoryLookup()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { ChallengeId = Guid.Empty, Email = "new@example.com" }));

        Assert.AreEqual("Please register again to obtain a verification challenge.", exception.Message);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
        Assert.AreEqual(0, sender.SendCallCount);
        Assert.IsNull(sender.LastBody);
    }

    // UT006-07 (Abnormal): a completed account cannot receive another registration OTP.
    [TestMethod]
    [TestCategory("UT006-06")]
    public async Task UT006_06_ResendRegistrationOtpAsync_ResendRegistrationOtpVerifiedAccountThrowsWithoutTokenOrEmailChanges_ResendRegistrationOtpVerifiedAccountThrowsWithoutTokenOrEmailChanges()
    {
        var user = EnabledUser();
        user.EmailVerifiedAt = Now.UtcDateTime;
        var users = new UserRepositoryStub(user);
        var tokens = new AuthTokenRepositoryStub();
        var challengeId = Guid.NewGuid();
        var token = new AuthToken
        {
            TokenId = challengeId,
            AppUserId = user.AppUserId,
            Purpose = AuthConstants.EmailVerificationPurpose,
            TokenHash = "original-hash",
            CreatedAt = Now.AddMinutes(-2).UtcDateTime,
            ExpiresAt = Now.AddMinutes(3).UtcDateTime,
            AttemptCount = 2
        };
        tokens.Tokens.Add(token);
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender);

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { ChallengeId = challengeId, Email = user.Email }));

        Assert.AreEqual("No pending registration found. Please register again.", exception.Message);
        Assert.AreEqual("original-hash", token.TokenHash);
        Assert.AreEqual(Now.AddMinutes(-2).UtcDateTime, token.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(3).UtcDateTime, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(2, token.AttemptCount);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
        Assert.AreEqual(0, sender.SendCallCount);
        Assert.IsNull(sender.LastBody);
    }

    // UT006-08 (Abnormal): token mutation is observable before a delivery failure is propagated.
    [TestMethod]
    [TestCategory("UT006-07")]
    public async Task UT006_07_ResendRegistrationOtpAsync_ResendRegistrationOtpEmailDeliveryFailurePropagatesAfterTokenUpdate_ResendRegistrationOtpEmailDeliveryFailurePropagatesAfterTokenUpdate()
    {
        var user = new AppUser
        {
            AppUserId = Guid.NewGuid(),
            Email = "new@example.com",
            FullName = "New User",
            PhoneNumber = "0918765432",
            Status = AuthConstants.PendingStatus,
            PasswordHash = "hashed:Str0ng!Pass"
        };
        var users = new UserRepositoryStub(user);
        var tokens = new AuthTokenRepositoryStub();
        var challengeId = Guid.NewGuid();
        var token = new AuthToken
        {
            TokenId = challengeId,
            AppUserId = user.AppUserId,
            Purpose = AuthConstants.EmailVerificationPurpose,
            TokenHash = "original-hash",
            CreatedAt = Now.AddSeconds(-61).UtcDateTime,
            ExpiresAt = Now.AddMinutes(4).UtcDateTime,
            AttemptCount = 4
        };
        tokens.Tokens.Add(token);
        var sender = new EmailSenderStub { FailDelivery = true };
        var clock = new TestTimeProvider(Now);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("access", Now.AddDays(1)), sender, clock);

        var exception = await Assert.ThrowsExactlyAsync<RegistrationEmailUnavailableException>(() => service.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { ChallengeId = challengeId, Email = user.Email }));

        Assert.AreEqual("We couldn't send your verification email. Please try again shortly.", exception.Message);
        Assert.AreEqual(60, exception.RetryAfterSeconds);
        Assert.IsInstanceOfType<InvalidOperationException>(exception.InnerException);
        Assert.AreNotEqual("original-hash", token.TokenHash);
        Assert.AreEqual(64, token.TokenHash.Length);
        Assert.AreEqual(Now.UtcDateTime, token.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(5).UtcDateTime, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, token.AttemptCount);
        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(0, sender.SendCallCount);
        Assert.IsNull(sender.LastBody);
    }

    // UT005-01 (Normal): a valid request creates a pending account, HMAC OTP challenge, and verification email.
    [TestMethod]
    [TestCategory("UT005-01")]
    public async Task UT005_01_InitiateRegistrationAsync_ValidDetails_CreatesPendingChallenge()
    {
        // Mục đích: xác minh RegisterAccount_ValidDetails_CreatesPendingChallenge khi thông tin đăng ký hợp lệ.
        // Arrange: thông tin đăng ký hợp lệ. Act: gửi đăng ký. Assert: tài khoản pending, OTP hash và email xác minh được tạo.
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        Assert.AreNotEqual(Guid.Empty, challenge.ChallengeId);
        Assert.AreEqual("new@example.com", users.Added?.Email);
        Assert.AreEqual("New User", users.Added?.FullName);
        Assert.AreEqual("0918765432", users.Added?.PhoneNumber);
        Assert.AreEqual("hashed:Str0ng!Pass", users.Added?.PasswordHash);
        Assert.AreEqual("pending", users.Added?.Status);
        Assert.IsNull(users.Added?.EmailVerifiedAt);
        var otp = tokens.Tokens.Single();
        Assert.AreEqual(challenge.ChallengeId, otp.TokenId);
        Assert.AreEqual("email_verification", otp.Purpose);
        Assert.AreEqual(users.Added?.AppUserId, otp.AppUserId);
        Assert.AreEqual(Now.UtcDateTime, otp.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(5).UtcDateTime, otp.ExpiresAt);
        Assert.IsNull(otp.UsedAt);
        Assert.AreEqual(0, otp.AttemptCount);
        Assert.AreEqual(CreateHasher().HashOtp(otp.TokenId, otp.Purpose, sender.LastOtp), otp.TokenHash);
        Assert.AreEqual(64, otp.TokenHash.Length);
        Assert.AreEqual("new@example.com", sender.LastTo);
        Assert.AreEqual("SOS SAFETY - Verification Code", sender.LastSubject);
        Assert.AreEqual(6, sender.LastOtp.Length);
    }

    [TestMethod]
    [TestCategory("UT005-04")]
    public async Task UT005_04_InitiateRegistrationAsync_InitiateRegistrationDeliveryFailureKeepsAccountPendingAndRetainsCooldown_InitiateRegistrationDeliveryFailureKeepsAccountPendingAndRetainsCooldown()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub { FailDelivery = true };
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        var request = ValidRegisterRequest("new@example.com");

        var error = await Assert.ThrowsExactlyAsync<RegistrationEmailUnavailableException>(() => service.InitiateRegistrationAsync(request));
        Assert.AreEqual(60, error.RetryAfterSeconds);
        Assert.AreEqual(AuthConstants.PendingStatus, users.Added!.Status);
        Assert.IsNull(users.Added.EmailVerifiedAt);
        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(0, sender.SendCallCount);
        Assert.IsNull(sender.LastBody);
        var retry = await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.InitiateRegistrationAsync(request));
        Assert.AreEqual(60, retry.RetryAfterSeconds);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(1, tokens.Tokens.Count);
    }

    // UT007-06 (Abnormal): an activated account cannot verify the consumed registration challenge again.
    [TestMethod]
    [TestCategory("UT007-05")]
    public async Task UT007_05_VerifyRegistrationOtpAsync_VerifyRegistrationOtpActivatedAccountCannotReuseConsumedChallenge_VerifyRegistrationOtpActivatedAccountCannotReuseConsumedChallenge()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        var otp = tokens.Tokens.Single();
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com", Otp = sender.LastOtp });
        var usedAt = otp.UsedAt;
        var verifiedAt = users.Added?.EmailVerifiedAt;
        var updatedAt = users.Added?.UpdatedAt;
        var findLatestCalls = tokens.FindLatestCallCount;

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(
            new VerifyOtpRequest { ChallengeId = challenge.ChallengeId, Email = "new@example.com", Otp = sender.LastOtp }));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(AuthConstants.ActiveStatus, users.Added?.Status);
        Assert.AreEqual(verifiedAt, users.Added?.EmailVerifiedAt);
        Assert.AreEqual(updatedAt, users.Added?.UpdatedAt);
        Assert.AreEqual(1, otp.AttemptCount);
        Assert.AreEqual(usedAt, otp.UsedAt);
        Assert.AreEqual(findLatestCalls, tokens.FindLatestCallCount);
    }

    // UT009-05 (Boundary): ExpiresAt is exclusive, so an OTP expiring exactly now is rejected.
    [TestMethod]
    [TestCategory("UT009-06")]
    public async Task UT009_06_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpExpiresExactlyNowThrowsWithoutConsumingOtp_VerifyForgotPasswordOtpExpiresExactlyNowThrowsWithoutConsumingOtp()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(EnabledUser()), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = "user@example.com", LoginType = "USER" });
        clock.Advance(TimeSpan.FromMinutes(5));
        var otp = tokens.Tokens.Single();
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = sender.LastOtp }));
        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(0, otp.AttemptCount);
        Assert.IsNull(otp.UsedAt);
        Assert.IsFalse(tokens.Tokens.Any(t => t.Purpose == AuthConstants.PasswordResetPurpose));
    }

    // UT009-01 (Normal): a valid USER OTP is consumed and exchanged for a hashed 15-minute reset token.
    [TestMethod]
    [TestCategory("UT009-02")]
    public async Task UT009_02_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpValidUserOtpReturnsHashedResetToken_VerifyForgotPasswordOtpValidUserOtpReturnsHashedResetToken()
    {
        var user = EnabledUser();
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, devices: devices);
        await service.LoginAsync(new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER" });
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var otpRequest = new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = sender.LastOtp };
        var otpRecord = tokens.Tokens.Single(t => t.Purpose == AuthConstants.OtpPurpose);
        var originalPasswordHash = user.PasswordHash;
        var reset = await service.VerifyForgotPasswordOtpAsync(otpRequest);
        var resetRecord = tokens.Tokens.Single(t => t.Purpose == AuthConstants.PasswordResetPurpose);
        Assert.AreEqual(32, Convert.FromBase64String(reset).Length);
        Assert.AreEqual(1, otpRecord.AttemptCount);
        Assert.AreEqual(Now.UtcDateTime, otpRecord.UsedAt);
        Assert.AreEqual(CreateHasher().HashRandomToken(reset), resetRecord.TokenHash);
        Assert.AreNotEqual(reset, resetRecord.TokenHash);
        Assert.AreEqual(user.AppUserId, resetRecord.AppUserId);
        Assert.IsNull(resetRecord.StaffId);
        Assert.AreEqual(Now.UtcDateTime, resetRecord.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(15).UtcDateTime, resetRecord.ExpiresAt);
        Assert.IsNull(resetRecord.UsedAt);
        Assert.AreEqual(3, tokens.InvalidateCallCount);
        CollectionAssert.AreEqual(
            new[] { AuthConstants.PasswordResetPurpose, AuthConstants.OtpPurpose, AuthConstants.PasswordResetPurpose },
            tokens.InvalidatedPurposes.ToArray());
        Assert.AreEqual(originalPasswordHash, user.PasswordHash);
        var request = new ResetPasswordRequest { Email = user.Email, LoginType = "USER", ResetToken = reset, NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" };
        await service.ResetPasswordAsync(request);
        Assert.IsNotNull(resetRecord.UsedAt);
        Assert.IsTrue(devices.Devices.All(d => d.RevokedAt != null));
        await Assert.ThrowsExactlyAsync<ExpiredPasswordResetException>(() => service.ResetPasswordAsync(request));
    }

    // UT009-02 (Normal): a valid STAFF OTP creates a staff-owned hashed reset token.
    [TestMethod]
    [TestCategory("UT009-03")]
    public async Task UT009_03_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpValidStaffOtpReturnsStaffOwnedHashedResetToken_VerifyForgotPasswordOtpValidStaffOtpReturnsStaffOwnedHashedResetToken()
    {
        var staff = new Staff
        {
            StaffId = Guid.NewGuid(), Email = "staff@example.com", FullName = "Staff",
            Position = "Dispatcher", Status = AuthConstants.ActiveStatus, PasswordHash = "staff-hash"
        };
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = staff.Email, LoginType = "STAFF" });
        var otp = tokens.Tokens.Single(t => t.Purpose == AuthConstants.OtpPurpose);

        var reset = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest
        {
            Email = " STAFF@example.com ", LoginType = "staff", Otp = sender.LastOtp
        });

        var resetRecord = tokens.Tokens.Single(t => t.Purpose == AuthConstants.PasswordResetPurpose);
        Assert.AreEqual(32, Convert.FromBase64String(reset).Length);
        Assert.AreEqual(1, otp.AttemptCount);
        Assert.AreEqual(Now.UtcDateTime, otp.UsedAt);
        Assert.AreEqual(staff.StaffId, resetRecord.StaffId);
        Assert.IsNull(resetRecord.AppUserId);
        Assert.AreEqual(CreateHasher().HashRandomToken(reset), resetRecord.TokenHash);
        Assert.AreEqual(Now.UtcDateTime, resetRecord.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(15).UtcDateTime, resetRecord.ExpiresAt);
        Assert.IsNull(resetRecord.UsedAt);
        Assert.AreEqual(3, tokens.InvalidateCallCount);
        CollectionAssert.AreEqual(
            new[] { AuthConstants.PasswordResetPurpose, AuthConstants.OtpPurpose, AuthConstants.PasswordResetPurpose },
            tokens.InvalidatedPurposes.ToArray());
        Assert.AreEqual("staff-hash", staff.PasswordHash);
        Assert.AreEqual(AuthConstants.ActiveStatus, staff.Status);
    }

    // UT009-03 (Abnormal): one wrong OTP persists one failed attempt without issuing a reset token.
    [TestMethod]
    [TestCategory("UT009-04")]
    public async Task UT009_04_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpWrongOtpIncrementsAttemptWithoutIssuingResetToken_VerifyForgotPasswordOtpWrongOtpIncrementsAttemptWithoutIssuingResetToken()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var otp = tokens.Tokens.Single();
        var wrongOtp = sender.LastOtp == "000000" ? "111111" : "000000";

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = wrongOtp }));

        Assert.AreEqual("Invalid OTP or too many invalid attempts.", exception.Message);
        Assert.AreEqual(1, otp.AttemptCount);
        Assert.IsNull(otp.UsedAt);
        Assert.IsFalse(tokens.Tokens.Any(t => t.Purpose == AuthConstants.PasswordResetPurpose));
        Assert.AreEqual("hash", user.PasswordHash);
    }

    // UT009-06 (Abnormal): a consumed OTP cannot create another reset token.
    [TestMethod]
    [TestCategory("UT009-07")]
    public async Task UT009_07_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpConsumedOtpCannotBeReused_VerifyForgotPasswordOtpConsumedOtpCannotBeReused()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });
        var request = new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = sender.LastOtp };
        await service.VerifyForgotPasswordOtpAsync(request);
        var otp = tokens.Tokens.Single(t => t.Purpose == AuthConstants.OtpPurpose);
        var resetRecord = tokens.Tokens.Single(t => t.Purpose == AuthConstants.PasswordResetPurpose);
        var usedAt = otp.UsedAt;
        var resetHash = resetRecord.TokenHash;
        var tokenCount = tokens.Tokens.Count;

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(request));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(1, otp.AttemptCount);
        Assert.AreEqual(usedAt, otp.UsedAt);
        Assert.AreEqual(tokenCount, tokens.Tokens.Count);
        Assert.AreEqual(resetHash, resetRecord.TokenHash);
    }

    // UT009-07 (Abnormal): an unknown owner receives the generic OTP error without token access.
    [TestMethod]
    [TestCategory("UT009-08")]
    public async Task UT009_08_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpUnknownEmailThrowsWithoutTokenChanges_VerifyForgotPasswordOtpUnknownEmailThrowsWithoutTokenChanges()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = "unknown@example.com", LoginType = "USER", Otp = "123456" }));

        Assert.AreEqual("OTP expired or invalid email.", exception.Message);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
    }

    // UT009-08 (Abnormal): invalid OTP format is rejected before owner or token lookup.
    [TestMethod]
    [TestCategory("UT009-09")]
    public async Task UT009_09_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpInvalidOtpFormatThrowsBeforeRepositoryLookup_VerifyForgotPasswordOtpInvalidOtpFormatThrowsBeforeRepositoryLookup()
    {
        var users = new UserRepositoryStub(EnabledUser());
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "USER", Otp = "12345" }));

        Assert.AreEqual("OTP must be exactly 6 digits.", exception.Message);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
    }

    // UT009-09 (Abnormal): an ineligible account is rejected inside the transaction before OTP consumption.
    [TestMethod]
    [TestCategory("UT009-10")]
    public async Task UT009_10_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpSuspendedAccountThrowsWithoutConsumingOtp_VerifyForgotPasswordOtpSuspendedAccountThrowsWithoutConsumingOtp()
    {
        var user = EnabledUser();
        user.Status = "suspended";
        var tokens = new AuthTokenRepositoryStub();
        var otp = new AuthToken
        {
            TokenId = Guid.NewGuid(), AppUserId = user.AppUserId, Purpose = AuthConstants.OtpPurpose,
            TokenHash = "stored-hash", CreatedAt = Now.UtcDateTime, ExpiresAt = Now.AddMinutes(5).UtcDateTime
        };
        tokens.Tokens.Add(otp);
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = "123456" }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(0, otp.AttemptCount);
        Assert.IsNull(otp.UsedAt);
        Assert.IsFalse(tokens.Tokens.Any(t => t.Purpose == AuthConstants.PasswordResetPurpose));
        Assert.AreEqual("suspended", user.Status);
        Assert.AreEqual("hash", user.PasswordHash);
    }

    // UT009-10 (Abnormal): unsupported login type is rejected before owner and token lookup.
    [TestMethod]
    [TestCategory("UT009-11")]
    public async Task UT009_11_VerifyForgotPasswordOtpAsync_VerifyForgotPasswordOtpUnsupportedLoginTypeThrowsBeforeRepositoryLookup_VerifyForgotPasswordOtpUnsupportedLoginTypeThrowsBeforeRepositoryLookup()
    {
        var users = new UserRepositoryStub(null);
        var staffs = new StaffRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(users, staffs, tokens, new PasswordHasherStub(true),
            new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyForgotPasswordOtpAsync(
            new VerifyForgotPasswordOtpRequest { Email = "user@example.com", LoginType = "ADMIN", Otp = "123456" }));

        Assert.AreEqual("Unsupported login type.", exception.Message);
        Assert.AreEqual(0, users.FirstOrDefaultCallCount);
        Assert.AreEqual(0, staffs.FirstOrDefaultCallCount);
        Assert.AreEqual(0, tokens.FindLatestCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
    }

    // UT006-01 (Normal): a valid resend after the cooldown refreshes the persisted challenge and sends a new OTP.
    [TestMethod]
    [TestCategory("UT006-01")]
    public async Task UT006_01_ResendRegistrationOtpAsync_ResendRegistrationOtpAfterCooldownRefreshesExistingChallenge_ResendRegistrationOtpAfterCooldownRefreshesExistingChallenge()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var challenge = await service.InitiateRegistrationAsync(ValidRegisterRequest("new@example.com"));
        var token = tokens.Tokens.Single();
        var originalId = token.TokenId;
        token.AttemptCount = 3;
        var restarted = CreateService(users, new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        clock.Advance(TimeSpan.FromSeconds(61));

        var response = await restarted.ResendRegistrationOtpAsync(new ResendRegistrationOtpRequest
        {
            ChallengeId = challenge.ChallengeId,
            Email = " new@example.com "
        });

        Assert.AreEqual(originalId, response.ChallengeId);
        Assert.AreSame(token, tokens.Tokens.Single());
        Assert.AreEqual(1, tokens.Tokens.Count);
        Assert.AreEqual(clock.GetUtcNow().UtcDateTime, token.CreatedAt);
        Assert.AreEqual(clock.GetUtcNow().AddMinutes(5).UtcDateTime, token.ExpiresAt);
        Assert.IsNull(token.UsedAt);
        Assert.AreEqual(0, token.AttemptCount);
        Assert.AreEqual(CreateHasher().HashOtp(token.TokenId, token.Purpose, sender.LastOtp), token.TokenHash);
        Assert.AreEqual(2, sender.SendCallCount);
        Assert.AreEqual("new@example.com", sender.LastTo);
        Assert.AreEqual("SOS SAFETY - Verification Code", sender.LastSubject);
        Assert.AreEqual(6, sender.LastOtp.Length);
        Assert.AreEqual("hashed:Str0ng!Pass", users.Added?.PasswordHash);
        Assert.AreEqual("0918765432", users.Added?.PhoneNumber);
    }

    // UT011-01 (Normal): a valid USER refresh rotates only the selected session and preserves its absolute expiry.
    [TestMethod]
    [TestCategory("UT011-01")]
    public async Task UT011_01_RefreshTokenAsync_RefreshTokenValidUserRotatesRefreshTokenAndPreservesSessionExpiry_RefreshTokenValidUserRotatesRefreshTokenAndPreservesSessionExpiry()
    {
        const string refreshToken = "user-refresh-token";
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, user.AppUserId, false, refreshToken,
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var unrelatedSession = AddRefreshSession(devices, Guid.NewGuid(), false, "unrelated-refresh-token",
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalExpiry = session.ExpiresAt;
        var unrelatedHash = unrelatedSession.RefreshTokenHash;
        var unrelatedLastSeenAt = unrelatedSession.LastSeenAt;
        var provider = new AccessTokenProviderStub("new-access-token", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider,
            timeProvider: new TestTimeProvider(Now), devices: devices);

        var response = await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken });

        Assert.AreEqual("new-access-token", response.Token);
        Assert.AreEqual(Now.AddMinutes(15).UtcDateTime, response.ExpiresAt);
        Assert.AreEqual(user.AppUserId, response.UserId);
        Assert.AreEqual(user.Email, response.Email);
        Assert.AreEqual(user.FullName, response.FullName);
        Assert.AreEqual(user.UserType, response.Role);
        Assert.AreEqual(AuthConstants.UserLoginType, response.LoginType);
        Assert.IsFalse(string.IsNullOrWhiteSpace(response.RefreshToken));
        Assert.AreNotEqual(refreshToken, response.RefreshToken);
        Assert.AreNotEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(CreateHasher().HashRandomToken(response.RefreshToken), session.RefreshTokenHash);
        Assert.AreEqual(Now.UtcDateTime, session.LastSeenAt);
        Assert.AreEqual(originalExpiry, session.ExpiresAt);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(unrelatedHash, unrelatedSession.RefreshTokenHash);
        Assert.AreEqual(unrelatedLastSeenAt, unrelatedSession.LastSeenAt);
        Assert.AreEqual(1, provider.CreateCallCount);
        Assert.AreEqual(session.LoginDeviceId, provider.LastSessionId);
    }

    // UT011-02 (Normal): a valid STAFF refresh uses the staff owner branch and rotates the staff session.
    [TestMethod]
    [TestCategory("UT011-02")]
    public async Task UT011_02_RefreshTokenAsync_RefreshTokenValidStaffRotatesRefreshTokenAndReturnsStaffIdentity_RefreshTokenValidStaffRotatesRefreshTokenAndReturnsStaffIdentity()
    {
        const string refreshToken = "staff-refresh-token";
        var staff = new Staff
        {
            StaffId = Guid.NewGuid(), Email = "staff@example.com", FullName = "Staff User",
            Position = "Dispatcher", Status = AuthConstants.ActiveStatus, PasswordHash = "hash"
        };
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, staff.StaffId, true, refreshToken,
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalExpiry = session.ExpiresAt;
        var provider = new AccessTokenProviderStub("new-staff-access-token", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider,
            timeProvider: new TestTimeProvider(Now), devices: devices);

        var response = await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken });

        Assert.AreEqual("new-staff-access-token", response.Token);
        Assert.AreEqual(Now.AddMinutes(15).UtcDateTime, response.ExpiresAt);
        Assert.AreEqual(staff.StaffId, response.UserId);
        Assert.AreEqual(staff.Email, response.Email);
        Assert.AreEqual(staff.FullName, response.FullName);
        Assert.AreEqual(staff.Position, response.Role);
        Assert.AreEqual(AuthConstants.StaffLoginType, response.LoginType);
        Assert.IsFalse(string.IsNullOrWhiteSpace(response.RefreshToken));
        Assert.AreNotEqual(refreshToken, response.RefreshToken);
        Assert.AreNotEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(CreateHasher().HashRandomToken(response.RefreshToken), session.RefreshTokenHash);
        Assert.AreEqual(Now.UtcDateTime, session.LastSeenAt);
        Assert.AreEqual(originalExpiry, session.ExpiresAt);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(1, provider.CreateCallCount);
        Assert.AreEqual(session.LoginDeviceId, provider.LastSessionId);
    }

    // UT011-03 (Abnormal): whitespace is rejected before hashing or repository lookup.
    [TestMethod]
    [TestCategory("UT011-03")]
    public async Task UT011_03_RefreshTokenAsync_RefreshTokenWhitespaceTokenThrowsBeforeRepositoryLookup_RefreshTokenWhitespaceTokenThrowsBeforeRepositoryLookup()
    {
        var devices = new LoginDeviceRepositoryStub();
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(EnabledUser()), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider, devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = "   " }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(0, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(0, devices.TrackedLookupCallCount);
        Assert.AreEqual(0, provider.CreateCallCount);
        Assert.AreEqual(0, devices.Devices.Count);
    }

    // UT011-04 (Abnormal): an unknown opaque refresh token cannot rotate any session.
    [TestMethod]
    [TestCategory("UT011-04")]
    public async Task UT011_04_RefreshTokenAsync_RefreshTokenUnknownTokenThrowsWithoutSessionChanges_RefreshTokenUnknownTokenThrowsWithoutSessionChanges()
    {
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, user.AppUserId, false, "stored-refresh-token",
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalLastSeenAt = session.LastSeenAt;
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider, devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = "unknown-refresh-token" }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(originalLastSeenAt, session.LastSeenAt);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(1, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(0, devices.TrackedLookupCallCount);
        Assert.AreEqual(0, provider.CreateCallCount);
    }

    // UT011-05 (Abnormal): a revoked session is rejected without rotating its token.
    [TestMethod]
    [TestCategory("UT011-05")]
    public async Task UT011_05_RefreshTokenAsync_RefreshTokenRevokedSessionThrowsWithoutRotation_RefreshTokenRevokedSessionThrowsWithoutRotation()
    {
        const string refreshToken = "revoked-refresh-token";
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, user.AppUserId, false, refreshToken,
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime, Now.AddMinutes(-1).UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalLastSeenAt = session.LastSeenAt;
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider,
            timeProvider: new TestTimeProvider(Now), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(originalLastSeenAt, session.LastSeenAt);
        Assert.AreEqual(Now.AddMinutes(-1).UtcDateTime, session.RevokedAt);
        Assert.AreEqual(1, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(1, devices.TrackedLookupCallCount);
        Assert.AreEqual(0, provider.CreateCallCount);
    }

    // UT011-06 (Abnormal): a disabled owner cannot use an otherwise valid refresh session.
    [TestMethod]
    [TestCategory("UT011-06")]
    public async Task UT011_06_RefreshTokenAsync_RefreshTokenDisabledAccountThrowsWithoutRotation_RefreshTokenDisabledAccountThrowsWithoutRotation()
    {
        const string refreshToken = "disabled-owner-refresh-token";
        var user = EnabledUser();
        user.Status = "suspended";
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, user.AppUserId, false, refreshToken,
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalLastSeenAt = session.LastSeenAt;
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider,
            timeProvider: new TestTimeProvider(Now), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<AccountDisabledException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken }));

        Assert.AreEqual("This account is disabled.", exception.Message);
        Assert.AreEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(originalLastSeenAt, session.LastSeenAt);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(1, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(1, devices.TrackedLookupCallCount);
        Assert.AreEqual(0, provider.CreateCallCount);
    }

    // UT011-07 (Abnormal): the previous token is no longer accepted after rotation.
    [TestMethod]
    [TestCategory("UT011-07")]
    public async Task UT011_07_RefreshTokenAsync_RefreshTokenRotatedTokenCannotBeReused_RefreshTokenRotatedTokenCannotBeReused()
    {
        const string refreshToken = "single-use-refresh-token";
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, user.AppUserId, false, refreshToken,
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider,
            timeProvider: new TestTimeProvider(Now), devices: devices);
        var rotated = await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken });
        var rotatedHash = session.RefreshTokenHash;
        var rotatedLastSeenAt = session.LastSeenAt;

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(CreateHasher().HashRandomToken(rotated.RefreshToken), rotatedHash);
        Assert.AreEqual(rotatedHash, session.RefreshTokenHash);
        Assert.AreEqual(rotatedLastSeenAt, session.LastSeenAt);
        Assert.AreEqual(2, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(1, devices.TrackedLookupCallCount);
        Assert.AreEqual(1, provider.CreateCallCount);
    }

    // UT011-08 (Boundary): expiry is exclusive, so ExpiresAt == Now is rejected.
    [TestMethod]
    [TestCategory("UT011-08")]
    public async Task UT011_08_RefreshTokenAsync_RefreshTokenExpiresExactlyNowThrowsWithoutRotation_RefreshTokenExpiresExactlyNowThrowsWithoutRotation()
    {
        const string refreshToken = "boundary-refresh-token";
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, user.AppUserId, false, refreshToken,
            Now.AddDays(-90).UtcDateTime, Now.UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalLastSeenAt = session.LastSeenAt;
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider,
            timeProvider: new TestTimeProvider(Now), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(originalLastSeenAt, session.LastSeenAt);
        Assert.AreEqual(Now.UtcDateTime, session.ExpiresAt);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(1, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(1, devices.TrackedLookupCallCount);
        Assert.AreEqual(0, provider.CreateCallCount);
    }

    // UT011-09 (Abnormal): a session whose owner no longer exists cannot be refreshed.
    [TestMethod]
    [TestCategory("UT011-09")]
    public async Task UT011_09_RefreshTokenAsync_RefreshTokenMissingOwnerThrowsWithoutRotation_RefreshTokenMissingOwnerThrowsWithoutRotation()
    {
        const string refreshToken = "missing-owner-refresh-token";
        var devices = new LoginDeviceRepositoryStub();
        var session = AddRefreshSession(devices, Guid.NewGuid(), false, refreshToken,
            Now.AddDays(-1).UtcDateTime, Now.AddDays(89).UtcDateTime);
        var originalHash = session.RefreshTokenHash;
        var originalLastSeenAt = session.LastSeenAt;
        var users = new UserRepositoryStub(null);
        var provider = new AccessTokenProviderStub("access", Now.AddMinutes(15));
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), provider, timeProvider: new TestTimeProvider(Now), devices: devices);

        var exception = await Assert.ThrowsExactlyAsync<InvalidAuthTokenException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = refreshToken }));

        Assert.AreEqual("Invalid or expired token.", exception.Message);
        Assert.AreEqual(originalHash, session.RefreshTokenHash);
        Assert.AreEqual(originalLastSeenAt, session.LastSeenAt);
        Assert.IsNull(session.RevokedAt);
        Assert.AreEqual(1, users.FirstOrDefaultCallCount);
        Assert.AreEqual(1, devices.FindByRefreshHashCallCount);
        Assert.AreEqual(1, devices.TrackedLookupCallCount);
        Assert.AreEqual(0, provider.CreateCallCount);
    }

    // UT011-10 (Abnormal): concurrent reuse allows one atomic rotation and rejects the competing request.
    [TestMethod]
    [TestCategory("UT011-10")]
    public async Task UT011_10_RefreshTokenAsync_ConcurrentRefreshAllowsOnlyOneRotationAndPreservesAbsoluteExpiry_ConcurrentRefreshAllowsOnlyOneRotationAndPreservesAbsoluteExpiry()
    {
        var user = EnabledUser();
        var devices = new LoginDeviceRepositoryStub();
        var provider = new AccessTokenProviderStub("jwt", Now.AddMinutes(15));
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true), provider, devices: devices);
        var login = await service.LoginAsync(new LoginRequest { Username = user.Email, Password = "password", LoginType = "USER" });
        var device = devices.Devices.Single();
        var originalHash = device.RefreshTokenHash;
        var originalExpiry = device.ExpiresAt;
        async Task<bool> Rotate()
        {
            try { await service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = login.RefreshToken }); return true; }
            catch (InvalidAuthTokenException) { return false; }
        }
        var results = await Task.WhenAll(Rotate(), Rotate());
        Assert.AreEqual(1, results.Count(x => x));
        Assert.AreEqual(1, results.Count(x => !x));
        Assert.AreNotEqual(originalHash, device.RefreshTokenHash);
        Assert.AreEqual(Now.UtcDateTime, device.LastSeenAt);
        Assert.AreEqual(originalExpiry, device.ExpiresAt);
        Assert.AreEqual(Now.AddDays(90).UtcDateTime, device.ExpiresAt);
        Assert.IsNull(device.RevokedAt);
        Assert.AreEqual(2, provider.CreateCallCount);
        Assert.AreEqual(device.LoginDeviceId, provider.LastSessionId);
    }

    // UT010-02 (Normal): a valid STAFF reset updates staff fields and revokes only staff-owned sessions.
    [TestMethod]
    [TestCategory("UT010-02")]
    public async Task UT010_02_ResetPasswordAsync_ResetPasswordValidStaffRequestUpdatesPasswordAndRevokesStaffSessions_ResetPasswordValidStaffRequestUpdatesPasswordAndRevokesStaffSessions()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@example.com", FullName = "Staff", Position = "Dispatcher", Status = "active", PasswordHash = "hash", MustChangePassword = true };
        var tokens = new AuthTokenRepositoryStub();
        var devices = new LoginDeviceRepositoryStub();
        var sender = new EmailSenderStub();
        var passwordHasher = new PasswordHasherStub(true);
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), tokens, passwordHasher, new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, devices: devices);
        await service.LoginAsync(new LoginRequest { Username = staff.Email, Password = "password", LoginType = "STAFF" });
        var staffSession = devices.Devices.Single();
        var foreignUserSession = new LoginDevice
        {
            LoginDeviceId = Guid.NewGuid(), AppUserId = Guid.NewGuid(),
            ExpiresAt = Now.AddDays(1).UtcDateTime
        };
        devices.Devices.Add(foreignUserSession);
        Assert.AreEqual(staff.StaffId, staffSession.StaffId);
        Assert.IsNull(staffSession.AppUserId);
        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = staff.Email, LoginType = "STAFF" });
        var reset = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = staff.Email, LoginType = "STAFF", Otp = sender.LastOtp });
        var resetRecord = tokens.Tokens.Single(t => t.Purpose == AuthConstants.PasswordResetPurpose);
        var invalidationCount = tokens.InvalidateCallCount;

        await service.ResetPasswordAsync(new ResetPasswordRequest { Email = staff.Email, LoginType = "STAFF", ResetToken = reset, NewPassword = "Str0ng!Pass", ConfirmPassword = "Str0ng!Pass" });

        Assert.AreEqual("hashed:Str0ng!Pass", staff.PasswordHash);
        Assert.IsFalse(staff.MustChangePassword);
        Assert.AreEqual(Now.UtcDateTime, staff.UpdatedAt);
        Assert.AreEqual(Now.UtcDateTime, staff.EmailVerifiedAt);
        Assert.AreEqual(AuthConstants.ActiveStatus, staff.Status);
        Assert.AreEqual(1, passwordHasher.HashCallCount);
        Assert.AreEqual(Now.UtcDateTime, resetRecord.UsedAt);
        Assert.AreEqual(Now.UtcDateTime, staffSession.RevokedAt);
        Assert.IsNull(foreignUserSession.RevokedAt);
        Assert.AreEqual(1, devices.RevokeAllCallCount);
        Assert.AreEqual(invalidationCount + 3, tokens.InvalidateCallCount);
        CollectionAssert.AreEqual(
            new[] { AuthConstants.EmailVerificationPurpose, AuthConstants.OtpPurpose, AuthConstants.PasswordResetPurpose },
            tokens.InvalidatedPurposes.TakeLast(3).ToArray());
    }

    // UT006-04 / UT007-05 (Abnormal): a stale challenge cannot replace or consume the latest registration OTP.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-01.01-01, UTD-01.01-02.
    [TestCategory("UT005-06")]
    public async Task UT005_06_InitiateRegistrationAsync_StaleChallenge_PreservesLatestChallenge()
    {
        // Arrange: Chuẩn bị đăng ký lại để tạo thử thách mới.
        // Act: Gọi InitiateRegistrationAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh OTP cũ không sửa thử thách mới và chỉ OTP mới kích hoạt tài khoản.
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
        var currentToken = tokens.Tokens.Last();
        var currentHash = currentToken.TokenHash;
        var currentCreatedAt = currentToken.CreatedAt;
        var currentExpiresAt = currentToken.ExpiresAt;
        var sentBeforeVerification = sender.SendCallCount;
        var verificationException = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.VerifyRegistrationOtpAsync(
            new VerifyOtpRequest { Email = "new@example.com", Otp = sender.LastOtp, ChallengeId = old.ChallengeId }));
        Assert.AreEqual("OTP expired or invalid email.", verificationException.Message);
        Assert.AreEqual(AuthConstants.PendingStatus, users.Added?.Status);
        Assert.IsNull(users.Added?.EmailVerifiedAt);
        Assert.AreEqual(currentHash, currentToken.TokenHash);
        Assert.AreEqual(currentCreatedAt, currentToken.CreatedAt);
        Assert.AreEqual(currentExpiresAt, currentToken.ExpiresAt);
        Assert.IsNull(currentToken.UsedAt);
        Assert.AreEqual(0, currentToken.AttemptCount);
        Assert.AreEqual(sentBeforeVerification, sender.SendCallCount);
        clock.Advance(TimeSpan.FromSeconds(60));
        var latest = tokens.Tokens.Last();
        var tokenCount = tokens.Tokens.Count;
        var latestHash = latest.TokenHash;
        var latestCreatedAt = latest.CreatedAt;
        var latestExpiresAt = latest.ExpiresAt;
        var latestUsedAt = latest.UsedAt;
        var latestAttemptCount = latest.AttemptCount;
        var emailBody = sender.LastBody;
        var successfulEmails = sender.SendCallCount;

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ResendRegistrationOtpAsync(
            new ResendRegistrationOtpRequest { Email = "new@example.com", ChallengeId = old.ChallengeId }));

        Assert.AreEqual("Registration changed. Please register again.", exception.Message);
        Assert.AreEqual(tokenCount, tokens.Tokens.Count);
        Assert.AreEqual(latestHash, latest.TokenHash);
        Assert.AreEqual(latestCreatedAt, latest.CreatedAt);
        Assert.AreEqual(latestExpiresAt, latest.ExpiresAt);
        Assert.AreEqual(latestUsedAt, latest.UsedAt);
        Assert.AreEqual(latestAttemptCount, latest.AttemptCount);
        Assert.AreEqual(successfulEmails, sender.SendCallCount);
        Assert.AreEqual(emailBody, sender.LastBody);
        await service.VerifyRegistrationOtpAsync(new VerifyOtpRequest { Email = "new@example.com", Otp = sender.LastOtp, ChallengeId = current.ChallengeId });
        Assert.AreEqual("active", users.Added?.Status);
        Assert.AreEqual("Actual Owner", users.Added?.FullName);
    }

    [TestMethod]
    [TestCategory("UT002-05")]
    public async Task UT002_05_ChangePasswordAsync_FiveWrongGuesses_LocksForFiveMinutes()
    {
        // Mục đích: xác minh đổi mật khẩu qua mốc khóa với điều kiện năm lần nhập sai mật khẩu cũ.
        // Arrange: năm lần nhập sai mật khẩu cũ.
        // Act: đổi mật khẩu qua mốc khóa.
        // Assert: khóa năm phút rồi cho thử lại; hash cũ không đổi.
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

    // UT008-06 (Boundary): the fifth send is allowed, while the sixth is locked for ten minutes.
    [TestMethod]
    [TestCategory("UT009-01")]
    public async Task UT009_01_VerifyForgotPasswordOtpAsync_ForgotPasswordFifthCodeUsableAndSuccessClearsSendLock_ForgotPasswordFifthCodeUsableAndSuccessClearsSendLock()
    {
        var user = EnabledUser();
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var send = new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" };
        for (var i = 0; i < 5; i++) { await service.InitiateForgotPasswordAsync(send); clock.Advance(TimeSpan.FromMinutes(1)); }
        Assert.AreEqual(5, sender.SendCallCount);
        Assert.AreEqual(5, tokens.Tokens.Count(t => t.Purpose == AuthConstants.OtpPurpose));
        Assert.AreEqual(4, tokens.Tokens.Count(t => t.Purpose == AuthConstants.OtpPurpose && t.UsedAt != null));
        Assert.AreEqual(Now.AddMinutes(4).UtcDateTime, tokens.Tokens.Last().CreatedAt);
        var exception = await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.InitiateForgotPasswordAsync(send));
        Assert.AreEqual(540, exception.RetryAfterSeconds);
        Assert.AreEqual(5, sender.SendCallCount);
        Assert.AreEqual(5, tokens.Tokens.Count(t => t.Purpose == AuthConstants.OtpPurpose));
        var reset = await service.VerifyForgotPasswordOtpAsync(new VerifyForgotPasswordOtpRequest { Email = user.Email, LoginType = "USER", Otp = sender.LastOtp });
        await service.ResetPasswordAsync(new ResetPasswordRequest { Email = user.Email, LoginType = "USER", ResetToken = reset, NewPassword = " Str0ng! Pass ", ConfirmPassword = " Str0ng! Pass " });
        Assert.AreEqual("hashed: Str0ng! Pass ", user.PasswordHash);
        await service.InitiateForgotPasswordAsync(send);
        Assert.AreEqual(6, sender.SendCallCount);
    }

    // UT008-03 (Abnormal): unknown email follows the same send limit while revealing no account existence.
    [TestMethod]
    [TestCategory("UT008-03")]
    public async Task UT008_03_InitiateForgotPasswordAsync_UnknownEmailHasSameFiveSendLimitAndTenMinuteUnlock_UnknownEmailHasSameFiveSendLimitAndTenMinuteUnlock()
    {
        var clock = new TestTimeProvider(Now);
        var sender = new EmailSenderStub();
        var tokens = new AuthTokenRepositoryStub();
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(null), tokens, new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, clock);
        var send = new ForgotPasswordRequest { Email = "unknown@example.com", LoginType = "USER" };
        for (var i = 0; i < 5; i++) { await service.InitiateForgotPasswordAsync(send); clock.Advance(TimeSpan.FromMinutes(1)); }
        var exception = await Assert.ThrowsExactlyAsync<AuthRateLimitException>(() => service.InitiateForgotPasswordAsync(send));
        Assert.AreEqual(540, exception.RetryAfterSeconds);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, tokens.InvalidateCallCount);
        Assert.AreEqual(0, sender.SendAttemptCount);
        Assert.IsNull(sender.LastBody);
        clock.Advance(TimeSpan.FromMinutes(9));
        await service.InitiateForgotPasswordAsync(send);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
    }

    [TestMethod]
    [TestCategory("UT349-01")]
    public void UT349_01_IsStrong_SharedRules_PreservesPermittedSpaces()
    {
        // Arrange: Chuẩn bị mật khẩu mạnh có khoảng trắng và hai ví dụ mật khẩu yếu.
        // Act: Gọi IsStrong với dữ liệu của từng trường hợp.
        // Assert: Xác minh ba validator dùng chính sách mạnh nhất quán.
        new RegisterRequestValidator().ValidateAndThrow(new RegisterRequest { FullName = "User", Email = "u@example.com", Phone = "0912345678", Password = " Aa1! xyz " });
        new ChangePasswordRequestValidator().ValidateAndThrow(new ChangePasswordRequest { OldPassword = "old", NewPassword = " Aa1! xyz ", ConfirmPassword = " Aa1! xyz " });
        new ResetPasswordRequestValidator().ValidateAndThrow(new ResetPasswordRequest { ResetToken = "token", NewPassword = " Aa1! xyz ", ConfirmPassword = " Aa1! xyz " });
        Assert.IsFalse(PasswordPolicy.IsStrong("Aa123456 "));
        Assert.IsFalse(PasswordPolicy.IsStrong("Aa1! x"));
    }

    // UT008-08 (Abnormal): delivery failure is hidden after token persistence and produces one warning log.
    [TestMethod]
    [TestCategory("UT008-07")]
    public async Task UT008_07_InitiateForgotPasswordAsync_InitiateForgotPasswordEmailDeliveryFailureKeepsGenericSuccessAndLogsWarning_InitiateForgotPasswordEmailDeliveryFailureKeepsGenericSuccessAndLogsWarning()
    {
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub { FailDelivery = true };
        var logger = new LoggerStub<AuthService>();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender, logger: logger);

        await service.InitiateForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email, LoginType = "USER" });

        var otp = tokens.Tokens.Single();
        Assert.AreEqual(AuthConstants.OtpPurpose, otp.Purpose);
        Assert.AreEqual(user.AppUserId, otp.AppUserId);
        Assert.AreEqual(Now.UtcDateTime, otp.CreatedAt);
        Assert.AreEqual(Now.AddMinutes(5).UtcDateTime, otp.ExpiresAt);
        Assert.AreEqual(64, otp.TokenHash.Length);
        Assert.AreEqual(1, sender.SendAttemptCount);
        Assert.AreEqual(0, sender.SendCallCount);
        var warning = logger.Entries.Single();
        Assert.AreEqual(LogLevel.Warning, warning.Level);
        Assert.AreEqual("Password reset email delivery failed; the caller can retry after cooldown.", warning.Message);
    }

    [TestMethod]
    [TestCategory("UT008-09")]
    public async Task UT008_09_InitiateForgotPasswordAsync_EmailUnconfigured_RejectsBeforeToken()
    {
        // Arrange: Chuẩn bị dịch vụ gửi email chưa cấu hình.
        // Act: Gọi InitiateForgotPasswordAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh báo không khả dụng và không tạo token hay gửi email.
        var user = EnabledUser();
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub { IsConfigured = false };
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);

        var exception = await Assert.ThrowsExactlyAsync<PasswordResetEmailUnavailableException>(() =>
            service.InitiateForgotPasswordAsync(new ForgotPasswordRequest
            {
                Email = user.Email,
                LoginType = "USER"
            }));

        Assert.AreEqual("We couldn't send the password reset email. Please try again shortly.", exception.Message);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.AreEqual(0, sender.SendAttemptCount);
    }

    [TestMethod]
    [DataRow("USER", DisplayName = "UT010_11_ResetPasswordAsync_PendingAccount_RequiresOtpAndStrongPassword")]
    [DataRow("STAFF", DisplayName = "UT010_12_ResetPasswordAsync_PendingAccount_RequiresOtpAndStrongPassword")]
    public async Task PendingAccount_RequiresEmailOtpAndStrongPasswordBeforeActivation(string type)
    {
        // Arrange: Chuẩn bị tài khoản USER hoặc STAFF ở trạng thái chờ.
        // Act: Gọi ResetPasswordAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh OTP hợp lệ và mật khẩu mạnh mới kích hoạt, token không được dùng lại.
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
        LoginDeviceRepositoryStub? devices = null, IGoogleIdentityVerifier? google = null,
        ILogger<AuthService>? logger = null, INotificationRepository? notifications = null,
        IDeviceLoginChallengeStore? deviceChallenges = null) =>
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
            devices ?? new LoginDeviceRepositoryStub(), new AuthUnitOfWorkStub(), CreateHasher(), logger, google, notifications,
            deviceChallenges: deviceChallenges);

    private sealed class GoogleVerifierStub(GoogleIdentity identity) : IGoogleIdentityVerifier
    {
        public Task<GoogleIdentity> VerifyAsync(string token, CancellationToken cancellationToken = default) => Task.FromResult(identity);
    }

    private sealed class RejectingGoogleVerifierStub : IGoogleIdentityVerifier
    {
        public Task<GoogleIdentity> VerifyAsync(string token, CancellationToken cancellationToken = default) =>
            throw new Google.Apis.Auth.InvalidJwtException("sensitive-token-marker");
    }

    // BR-030 / BR-032: failed third-party verification must preserve the linked account
    // and replace provider details with a generic authentication error.
    [TestMethod]
    [TestCategory("BR030-01")]
    // Thiết kế nghiệm thu: UTD-01.03-04, UTD-01.03-06 (phần từ chối của nhà cung cấp).
    [TestCategory("UT094-07")]
    public async Task UT094_07_GoogleLoginAsync_RejectedIdentity_HidesProviderDetails()
    {
        // Arrange: Chuẩn bị dịch vụ Google từ chối danh tính.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không lộ chi tiết lỗi, giữ định danh cũ và không cấp phiên.
        var user = EnabledUser();
        user.GoogleSub = "linked-google-sub";
        var devices = new LoginDeviceRepositoryStub();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null),
            new AuthTokenRepositoryStub(), new PasswordHasherStub(true),
            new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), devices: devices,
            google: new RejectingGoogleVerifierStub());

        var error = await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() =>
            service.GoogleLoginAsync(new() { IdToken = "sensitive-token-marker" }));

        Assert.IsFalse(error.Message.Contains("sensitive-token-marker", StringComparison.Ordinal));
        Assert.AreEqual("linked-google-sub", user.GoogleSub);
        Assert.IsEmpty(devices.Devices);
    }

    // Google quản lý địa chỉ email trùng với tài khoản đang hoạt động.
    [TestMethod]
    [TestCategory("BR027-01")]
    // Thiết kế nghiệm thu: UTD-01.03-06 (phần xác nhận quyền sở hữu khi email trùng).
    [TestCategory("UT094-02")]
    public async Task UT094_02_GoogleLoginAsync_AuthoritativeEmail_LinksWithoutPassword()
    {
        var user = EnabledUser();
        var users = new UserRepositoryStub(user);
        var passwords = new PasswordHasherStub(false);
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            passwords, new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Google Name", true, true)));

        var response = await service.GoogleLoginAsync(new() { IdToken = "verified-by-stub" });

        Assert.AreEqual(user.AppUserId, response.UserId);
        Assert.AreEqual("google-sub", user.GoogleSub);
        Assert.IsNotNull(user.PasswordHash);
        Assert.AreEqual(0, passwords.VerifyCallCount);
        Assert.IsNull(users.Added);
    }

    [TestMethod]
    [TestCategory("BR025-01")]
    [TestCategory("UT094-01")]
    public async Task UT094_01_GoogleLoginAsync_UnregisteredIdentity_CreatesCustomerAndReusesItOnRetry()
    {
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(null), tokens,
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender,
            google: new GoogleVerifierStub(new("google-sub", "New@gmail.com", " New User ", true, true)));

        var request = new GoogleLoginRequest { IdToken = "verified-by-stub" };
        var first = await service.GoogleLoginAsync(request);
        var created = users.Added!;
        var second = await service.GoogleLoginAsync(request);

        Assert.AreSame(created, users.Added);
        Assert.AreEqual(created.AppUserId, first.UserId);
        Assert.AreEqual(first.UserId, second.UserId);
        Assert.AreEqual("USER", first.LoginType);
        Assert.AreEqual("Customer", first.Role);
        Assert.AreEqual("active", created.Status);
        Assert.AreEqual("new@gmail.com", created.Email);
        Assert.AreEqual("New User", created.FullName);
        Assert.AreEqual("google-sub", created.GoogleSub);
        Assert.AreEqual(Now.UtcDateTime, created.EmailVerifiedAt);
        Assert.IsNull(created.PasswordHash);
        Assert.IsNull(created.PhoneNumber);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.IsNull(sender.LastBody);
    }

    [TestMethod]
    [TestCategory("BR028-01")]
    [TestCategory("BR032-01")]
    // Thiết kế nghiệm thu: UTD-01.03-02.
    [TestCategory("UT094-08")]
    public async Task UT094_08_GoogleLoginAsync_UntrustedEmail_RejectsLink()
    {
        // Arrange: Chuẩn bị email chưa xác minh hoặc không có xác nhận sở hữu.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối liên kết và không thay định danh.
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
    [TestCategory("BR029-01")]
    [TestCategory("UT094-09")]
    public async Task UT094_09_GoogleLoginAsync_LockedAccount_DeniesSignIn()
    {
        // Arrange: Chuẩn bị tài khoản bị khóa.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không thể đăng nhập hoặc liên kết định danh.
        var user = EnabledUser();
        user.Status = "Locked";
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Name", true, true)));
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.GoogleLoginAsync(new() { IdToken = "token" }));
        Assert.IsNull(user.GoogleSub);
    }

    [TestMethod]
    [TestCategory("BR032-01")]
    [TestCategory("UT094-10")]
    public async Task UT094_10_GoogleLoginAsync_ThirdPartyEmail_LinksWithPassword()
    {
        // Arrange: Chuẩn bị email bên thứ ba và mật khẩu ứng dụng chính xác.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh liên kết đúng tài khoản hiện hành.
        var user = EnabledUser();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("google-sub", user.Email, "Name", true, false)));
        var result = await service.GoogleLoginAsync(new() { IdToken = "token", ExistingPassword = "existing-password" });
        Assert.AreEqual(user.AppUserId, result.UserId);
        Assert.AreEqual("google-sub", user.GoogleSub);
    }

    [TestMethod]
    [TestCategory("UT094-11")]
    public async Task UT094_11_GoogleLoginAsync_ChangedProviderEmail_PreservesLinkedIdentity()
    {
        // Arrange: Chuẩn bị email Google thay đổi nhưng định danh đã liên kết còn khớp.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ mã và email của tài khoản hiện tại.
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
    [TestCategory("UT002-06")]
    public async Task UT002_06_ChangePasswordAsync_GoogleAccount_AddsPasswordWithoutChangingIdentity()
    {
        // Mục đích: xác minh thiết lập mật khẩu lần đầu với điều kiện tài khoản Google chưa có mật khẩu.
        // Arrange: tài khoản Google chưa có mật khẩu.
        // Act: thiết lập mật khẩu lần đầu.
        // Assert: hash mới thuộc cùng người dùng và không cho dùng lại luồng thiết lập.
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
    [TestCategory("UT002-07")]
    public async Task UT002_07_ChangePasswordAsync_MismatchedConfirmation_RejectsRequest()
    {
        // Mục đích: không thiết lập mật khẩu nếu xác nhận không khớp.
        // Arrange: tài khoản Google chưa có mật khẩu.
        var user = EnabledUser();
        user.PasswordHash = null;
        user.GoogleSub = "google-sub";
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(user.AppUserId, "USER",
            new() { NewPassword = "StrongPass1!", ConfirmPassword = "WrongPass1!" }));
        // Assert: mật khẩu vẫn trống.
        Assert.IsNull(user.PasswordHash);
    }

    [TestMethod]
    [TestCategory("UT002-08")]
    public async Task UT002_08_ChangePasswordAsync_DisabledAccount_RejectsRequest()
    {
        // Mục đích: tài khoản bị khóa không được thiết lập mật khẩu đầu tiên.
        // Arrange: tài khoản Google chưa có mật khẩu nhưng trạng thái bị khóa.
        var user = EnabledUser();
        user.PasswordHash = null;
        user.GoogleSub = "google-sub";
        user.Status = "Locked";
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));
        // Act và Assert: yêu cầu bị từ chối, mật khẩu vẫn trống.
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.ChangePasswordAsync(user.AppUserId, "USER",
            new() { NewPassword = "StrongPass1!", ConfirmPassword = "StrongPass1!" }));
        Assert.IsNull(user.PasswordHash);
    }

    [TestMethod]
    [DataRow("Administrator", DisplayName = "UT094_12_GoogleLoginAsync_ExistingStaff_PreservesRoleAndSession")]
    [DataRow("Dispatcher", DisplayName = "UT094_13_GoogleLoginAsync_ExistingStaff_PreservesRoleAndSession")]
    [DataRow("MapModerator", DisplayName = "UT094_14_GoogleLoginAsync_ExistingStaff_PreservesRoleAndSession")]
    public async Task GoogleLogin_StaffPreservesIdentityRolePasswordAndCreatesStaffSession(string role)
    {
        // Arrange: Chuẩn bị nhân viên có vai trò và mật khẩu đã lưu.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ hồ sơ, vai trò và gắn phiên đúng nhân viên.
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
    [DataRow("Customer", DisplayName = "UT094_15_GoogleLoginAsync_UserRequestsStaffMode_DeniesWithoutChangingRole")]
    [DataRow("Supporter", DisplayName = "UT094_16_GoogleLoginAsync_UserRequestsStaffMode_DeniesWithoutChangingRole")]
    public async Task GoogleLogin_UserCannotAccessStaffLogin(string role)
    {
        // Arrange: Chuẩn bị Customer hoặc Supporter dùng chế độ đăng nhập nhân viên.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối và giữ vai trò người dùng.
        var user = new AppUser { AppUserId = Guid.NewGuid(), Email = "user@gmail.com", GoogleSub = "user-sub", UserType = role, Status = "active" };
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("user-sub", user.Email, "Name", true, true)));
        var error = await Assert.ThrowsExactlyAsync<LoginAccessDeniedException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" }));
        Assert.AreEqual("You do not have permission to access this application.", error.Message);
        Assert.AreEqual(role, user.UserType);
    }

    [TestMethod]
    [TestCategory("UT094-17")]
    public async Task UT094_17_GoogleLoginAsync_UnknownStaff_RejectsWithoutCreatingUser()
    {
        // Arrange: Chuẩn bị email Google không thuộc nhân viên nào.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối và không tạo tài khoản thay thế.
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(null), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", "unknown@gmail.com", "Name", true, true)));
        await Assert.ThrowsExactlyAsync<AuthenticationFailedException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" }));
        Assert.IsNull(users.Added);
    }
    [TestMethod]
    [DataRow("pending", DisplayName = "UT094_18_GoogleLoginAsync_InactiveStaff_DeniesWithoutLinking")]
    [DataRow("suspended", DisplayName = "UT094_19_GoogleLoginAsync_InactiveStaff_DeniesWithoutLinking")]
    [DataRow("deleted", DisplayName = "UT094_20_GoogleLoginAsync_InactiveStaff_DeniesWithoutLinking")]
    [TestCategory("BR029-01")]
    public async Task GoogleLogin_NonActiveStaffCannotLinkOrLogin(string status)
    {
        // Arrange: Chuẩn bị nhân viên đang chờ, đình chỉ hoặc đã xóa.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không cấp phiên và không liên kết Google.
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Status = status };
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", staff.Email, "Name", true, true)));
        await Assert.ThrowsExactlyAsync<AccountDisabledException>(() => service.GoogleLoginAsync(new() { LoginType = "STAFF", IdToken = "token" }));
        Assert.IsNull(staff.GoogleSub);
    }
    [TestMethod]
    [TestCategory("UT094-21")]
    public async Task UT094_21_GoogleLoginAsync_ThirdPartyStaffEmail_RequiresMatchingProof()
    {
        // Arrange: Chuẩn bị email nhân viên dùng tên miền bên thứ ba.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh yêu cầu mật khẩu rồi từ chối nếu định danh đã thuộc subject khác.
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
    // Additional cross-domain registration coverage for an email owned by a staff account.
    [TestMethod]
    [TestCategory("UT005-05")]
    public async Task UT005_05_InitiateRegistrationAsync_InitiateRegistrationStaffEmailThrowsConflictWithoutSideEffects_InitiateRegistrationStaffEmailThrowsConflictWithoutSideEffects()
    {
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Status = "active" };
        var users = new UserRepositoryStub(null);
        var tokens = new AuthTokenRepositoryStub();
        var passwordHasher = new PasswordHasherStub(true);
        var sender = new EmailSenderStub();
        var service = CreateService(users, new StaffRepositoryStub(staff), tokens, passwordHasher,
            new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), sender);

        var exception = await Assert.ThrowsExactlyAsync<ConflictException>(() => service.InitiateRegistrationAsync(new()
        { Email = " STAFF@gmail.com ", FullName = "Name", Phone = "0912345678", Password = "StrongPass1!" }));

        Assert.AreEqual("Email is already registered.", exception.Message);
        Assert.IsNull(users.Added);
        Assert.AreEqual(0, passwordHasher.HashCallCount);
        Assert.AreEqual(0, tokens.Tokens.Count);
        Assert.IsNull(sender.LastBody);
    }

    [TestMethod]
    [TestCategory("UT094-22")]
    public async Task UT094_22_GoogleLoginAsync_StaffEmailInUserMode_DeniesProvisioning()
    {
        // Arrange: Chuẩn bị dùng email nhân viên ở chế độ người dùng.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối và không tự tạo người dùng.
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Status = "active" };
        var users = new UserRepositoryStub(null);
        var service = CreateService(users, new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            google: new GoogleVerifierStub(new("staff-sub", staff.Email, "Name", true, true)));

        await Assert.ThrowsExactlyAsync<LoginAccessDeniedException>(() => service.GoogleLoginAsync(new() { IdToken = "token" }));
        Assert.IsNull(users.Added);
    }
    [TestMethod]
    [TestCategory("UT002-09")]
    public async Task UT002_09_ChangePasswordAsync_GoogleStaff_PreservesIdentity()
    {
        // Mục đích: xác minh thiết lập mật khẩu lần đầu với điều kiện nhân viên Google chưa có mật khẩu.
        // Arrange: nhân viên Google chưa có mật khẩu.
        // Act: thiết lập mật khẩu lần đầu.
        // Assert: hash được lưu và Google subject giữ nguyên.
        var staff = new Staff { StaffId = Guid.NewGuid(), Email = "staff@gmail.com", Position = "Dispatcher", Status = "active", GoogleSub = "staff-sub" };
        var service = CreateService(new UserRepositoryStub(null), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(), new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)));
        await service.ChangePasswordAsync(staff.StaffId, "STAFF", new() { NewPassword = "StrongPass1!", ConfirmPassword = "StrongPass1!" });
        Assert.AreEqual("hashed:StrongPass1!", staff.PasswordHash); Assert.AreEqual("staff-sub", staff.GoogleSub);
    }

    [TestMethod]
    [TestCategory("UT094-23")]
    public async Task UT094_23_GoogleLoginAsync_LinkedStaff_PreservesIdentityAndRejectsInvalidType()
    {
        // Arrange: Chuẩn bị định danh đã liên kết, email mới và loại đăng nhập ADMIN.
        // Act: Gọi GoogleLoginAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ danh tính nhân viên và từ chối loại không hợp lệ.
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
        public int InvalidateCallCount { get; private set; }
        public List<string> InvalidatedPurposes { get; } = [];
        public int FindLatestCallCount { get; private set; }

        public Task<bool> WasRegistrationChallengeRevokedWithAccountUpdateAsync(Guid userId, string purpose,
            CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<AuthToken?> FindLatestAsync(Guid ownerId, bool isStaff, string purpose, CancellationToken cancellationToken = default)
        {
            FindLatestCallCount++;
            return Task.FromResult(Tokens.Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId) && t.Purpose == purpose).OrderByDescending(t => t.CreatedAt).FirstOrDefault());
        }
        public Task InvalidateAsync(Guid ownerId, bool isStaff, string purpose, DateTime now, CancellationToken cancellationToken = default)
        {
            InvalidateCallCount++;
            InvalidatedPurposes.Add(purpose);
            foreach (var token in Tokens.Where(t => (isStaff ? t.StaffId == ownerId : t.AppUserId == ownerId) && t.Purpose == purpose && t.UsedAt == null)) token.UsedAt = now;
            return Task.CompletedTask;
        }

        public Task<AuthToken?> FindLatestByContextAsync(Guid ownerId, string purpose, Guid contextId,
            CancellationToken cancellationToken = default) => Task.FromResult(Tokens
            .Where(t => t.AppUserId == ownerId && t.Purpose == purpose && t.ContextId == contextId)
            .OrderByDescending(t => t.CreatedAt).FirstOrDefault());

        public Task InvalidateByContextAsync(Guid ownerId, string purpose, Guid contextId, DateTime now,
            CancellationToken cancellationToken = default)
        {
            foreach (var token in Tokens.Where(t => t.AppUserId == ownerId && t.Purpose == purpose
                         && t.ContextId == contextId && t.UsedAt == null)) token.UsedAt = now;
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
        public int FirstOrDefaultCallCount { get; private set; }

        public Task<TEntity?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<IReadOnlyList<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TEntity>>([]);

        public virtual Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default)
        {
            FirstOrDefaultCallCount++;
            return Task.FromResult(
                entity is not null && predicate.Compile()(entity)
                    ? entity
                    : null);
        }

        public virtual Task<bool> ExistsAsync(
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
        public int RevokeAllCallCount { get; private set; }
        public int FindByRefreshHashCallCount { get; private set; }
        public int TrackedLookupCallCount { get; private set; }
        public override Task AddAsync(LoginDevice entity, CancellationToken cancellationToken = default) { Devices.Add(entity); return Task.CompletedTask; }
        public override Task<bool> ExistsAsync(Expression<Func<LoginDevice, bool>> predicate, CancellationToken cancellationToken = default) =>
            Task.FromResult(Devices.Any(predicate.Compile()));
        public Task<LoginDevice?> FindLatestActiveMobileAsync(Guid ownerId, DateTime now, CancellationToken cancellationToken = default) =>
            Task.FromResult(Devices.Where(device => device.AppUserId == ownerId && device.RevokedAt == null &&
                device.ExpiresAt > now && device.Platform is "android" or "ios")
                .OrderByDescending(device => device.CreatedAt).FirstOrDefault());
        public override Task<LoginDevice?> FirstOrDefaultAsync(Expression<Func<LoginDevice, bool>> predicate, CancellationToken cancellationToken = default)
        {
            TrackedLookupCallCount++;
            return Task.FromResult(Devices.FirstOrDefault(predicate.Compile()));
        }
        public Task<LoginDevice?> FindByRefreshHashAsync(string hash, CancellationToken cancellationToken = default)
        {
            FindByRefreshHashCallCount++;
            return Task.FromResult(Devices.FirstOrDefault(d => d.RefreshTokenHash == hash));
        }
        public Task RevokeAllAsync(Guid ownerId, bool isStaff, DateTime now, CancellationToken cancellationToken = default)
        {
            RevokeAllCallCount++;
            foreach (var device in Devices.Where(d => (isStaff ? d.StaffId == ownerId : d.AppUserId == ownerId) && d.RevokedAt == null)) device.RevokedAt = now;
            return Task.CompletedTask;
        }
    }

    private sealed class DeviceLoginChallengeStoreStub : IDeviceLoginChallengeStore
    {
        private DeviceLoginChallenge? _challenge;

        public Task<DeviceLoginChallenge?> ReadAsync(Guid accountId, CancellationToken ct) => Task.FromResult(_challenge);
        public Task WriteAsync(Guid accountId, DeviceLoginChallenge challenge, CancellationToken ct)
        {
            _challenge = challenge;
            return Task.CompletedTask;
        }
        public Task<bool> ReserveOtpEmailAsync(Guid accountId, TimeSpan cooldown, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class PasswordHasherStub(bool verifyResult) : IPasswordHasher
    {
        public int VerifyCallCount { get; private set; }
        public int HashCallCount { get; private set; }

        public bool Verify(string password, string? passwordHash)
        {
            VerifyCallCount++;
            return verifyResult;
        }

        public string Hash(string password)
        {
            HashCallCount++;
            return $"hashed:{password}";
        }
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

    private sealed class LoggerStub<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => EmptyScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));

        private sealed class EmptyScope : IDisposable
        {
            public static EmptyScope Instance { get; } = new();
            public void Dispose() { }
        }
    }

    [TestMethod]
    [DataRow("USER", false, DisplayName = "UT002_10_ChangePasswordAsync_ValidRequest_PersistsNoticeAndAttemptsEmail")]
    [DataRow("STAFF", false, DisplayName = "UT002_11_ChangePasswordAsync_ValidRequest_PersistsNoticeAndAttemptsEmail")]
    [DataRow("USER", true, DisplayName = "UT002_12_ChangePasswordAsync_ValidRequest_PersistsNoticeAndAttemptsEmail")]
    public async Task ChangePassword_CreatesPrivateNoticeAndSendsTimestampEmail(string loginType, bool failEmail)
    {
        // Arrange: Chuẩn bị yêu cầu đổi mật khẩu hợp lệ của USER hoặc STAFF.
        // Act: Gọi ChangePasswordAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh lưu thông báo riêng và thử gửi email có thời điểm đổi.
        var user = EnabledUser();
        var staff = new Staff { StaffId = user.AppUserId, Email = "staff@example.test", FullName = "Staff",
            Position = "Dispatcher", Status = "active", PasswordHash = "old-hash" };
        var notices = new Moq.Mock<INotificationRepository>();
        Notification? saved = null;
        notices.Setup(r => r.AddAsync(Moq.It.IsAny<Notification>(), Moq.It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((notice, _) => saved = notice).Returns(Task.CompletedTask);
        var email = new EmailSenderStub { FailDelivery = failEmail };
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(staff), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(true), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)),
            emailSender: email, notifications: notices.Object);
        await service.ChangePasswordAsync(user.AppUserId, loginType, new ChangePasswordRequest {
            OldPassword = "old-password", NewPassword = "Str0ng! NewPassword", ConfirmPassword = "Str0ng! NewPassword" });
        Assert.IsNotNull(saved);
        Assert.AreEqual(NotificationConstants.PasswordChangedType, saved.NotificationType);
        Assert.AreEqual(Now.UtcDateTime, saved.CreatedAt);
        StringAssert.Contains(saved.Content, "29/09/2026 08:00:00 (UTC+07:00)");
        var recipient = saved.NotificationRecipients.Single();
        Assert.AreEqual(loginType == "USER" ? user.AppUserId : (Guid?)null, recipient.AppUserId);
        Assert.AreEqual(loginType == "STAFF" ? user.AppUserId : (Guid?)null, recipient.StaffId);
        Assert.AreEqual(1, email.SendAttemptCount);
        if (!failEmail) {
            Assert.AreEqual(loginType == "USER" ? user.Email : staff.Email, email.LastTo);
            Assert.AreEqual(saved.Content, email.LastBody);
        }
        Assert.IsFalse(saved.Content.Contains("Str0ng! NewPassword"));
    }

    [TestMethod]
    [TestCategory("UT002-13")]
    public async Task UT002_13_ChangePasswordAsync_WrongCurrentPassword_SkipsNotification()
    {
        // Arrange: Chuẩn bị mật khẩu hiện tại không đúng.
        // Act: Gọi ChangePasswordAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối và không gửi thông báo.
        var user = EnabledUser(); var email = new EmailSenderStub();
        var notices = new Moq.Mock<INotificationRepository>();
        var service = CreateService(new UserRepositoryStub(user), new StaffRepositoryStub(null), new AuthTokenRepositoryStub(),
            new PasswordHasherStub(false), new AccessTokenProviderStub("jwt", Now.AddMinutes(15)), emailSender: email, notifications: notices.Object);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() => service.ChangePasswordAsync(user.AppUserId, "USER",
            new ChangePasswordRequest { OldPassword = "wrong", NewPassword = "Str0ng! NewPassword", ConfirmPassword = "Str0ng! NewPassword" }));
        Assert.AreEqual(0, email.SendAttemptCount);
        notices.Verify(r => r.AddAsync(Moq.It.IsAny<Notification>(), Moq.It.IsAny<CancellationToken>()), Moq.Times.Never);
    }

    private sealed class EmailSenderStub : IEmailSender, IEmailSenderReadiness
    {
        public bool IsConfigured { get; init; } = true;
        public bool FailDelivery { get; init; }
        public int SendAttemptCount { get; private set; }
        public int SendCallCount { get; private set; }
        public string? LastTo { get; private set; }
        public string? LastSubject { get; private set; }
        public string? LastBody { get; private set; }

        public string LastOtp => System.Text.RegularExpressions.Regex.Match(LastBody ?? string.Empty, @"\d{6}").Value;

        public Task SendEmailAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
        {
            SendAttemptCount++;
            if (FailDelivery) throw new InvalidOperationException("Failed to send email.");
            SendCallCount++;
            LastTo = to;
            LastSubject = subject;
            LastBody = body;
            return Task.CompletedTask;
        }
    }
}
