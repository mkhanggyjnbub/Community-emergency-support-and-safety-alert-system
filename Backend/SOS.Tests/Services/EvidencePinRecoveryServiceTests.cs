using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.DTOs.Evidence;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class EvidencePinRecoveryServiceTests
{
    // Mục đích: khôi phục Evidence PIN bằng OTP hợp lệ và chỉ cho dùng mã khôi phục một lần.
    [TestMethod]
    [TestCategory("UT236-01")]
    public async Task UT236_01_RequestAsyncVerifyOtpAsyncResetAsync_ValidOtp_ReplacesPinOnce()
    {
        // Arrange: Chuẩn bị tài khoản, PIN cũ và các dịch vụ giả lập.
        var harness = new RecoveryHarness();

        // Act: Gửi OTP, xác minh rồi đặt PIN mới.
        var challenge = await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));
        var otp = Regex.Match(harness.EmailBody!, @"\b\d{6}\b").Value;
        var verified = await harness.Service.VerifyOtpAsync(
            new VerifyEvidencePinRecoveryRequest(harness.UserId, otp));
        var status = await harness.Service.ResetAsync(
            new ResetEvidencePinRequest(
                harness.UserId,
                verified.RecoveryToken,
                "654321",
                "654321"));

        // Assert: PIN mới được băm và mã khôi phục không thể tái sử dụng.
        Assert.AreEqual(60, challenge.ExpiresInSeconds);
        Assert.IsTrue(status.HasPin);
        Assert.IsTrue(BCrypt.Net.BCrypt.Verify("654321", harness.Password.PasswordHash));
        Assert.IsNotNull(harness.StoredToken?.UsedAt);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.ResetAsync(
                new ResetEvidencePinRequest(
                    harness.UserId,
                    verified.RecoveryToken,
                    "111111",
                    "111111")));
    }

    // Mục đích: từ chối OTP đã hết hạn ở nhánh thời gian quá 60 giây.
    [TestMethod]
    [TestCategory("UT235-01")]
    public async Task UT235_01_RequestAsyncVerifyOtpAsync_OtpAfterExpiry_RejectsVerification()
    {
        // Arrange: Phát OTP và tăng đồng hồ 61 giây.
        var harness = new RecoveryHarness();
        await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));
        var otp = Regex.Match(harness.EmailBody!, @"\b\d{6}\b").Value;
        harness.Time.Advance(TimeSpan.FromSeconds(61));

        // Act: Xác minh OTP đã quá hạn.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.VerifyOtpAsync(
                new VerifyEvidencePinRecoveryRequest(harness.UserId, otp)));

        // Assert: Dịch vụ báo phiên hết hạn.
        StringAssert.Contains(exception.Message, "expired");
    }

    // Mục đích: ghi nhận một lần nhập sai OTP để áp dụng giới hạn thử lại.
    [TestMethod]
    [TestCategory("UT235-02")]
    public async Task UT235_02_RequestAsyncVerifyOtpAsync_WrongOtp_RecordsFailedAttempt()
    {
        // Arrange: Phát OTP hợp lệ cho tài khoản.
        var harness = new RecoveryHarness();
        await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));

        // Act: Nhập OTP sai.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.VerifyOtpAsync(
                new VerifyEvidencePinRecoveryRequest(harness.UserId, "000000")));

        // Assert: Bộ đếm lần nhập sai tăng lên một.
        Assert.AreEqual(1, harness.StoredToken?.AttemptCount);
    }

    // Mục đích: khóa OTP sau đúng năm lần nhập sai, kể cả khi nhập lại mã đúng.
    [TestMethod]
    [TestCategory("UT235-03")]
    public async Task UT235_03_RequestAsyncVerifyOtpAsync_FifthWrongOtp_LocksRecoveryToken()
    {
        // Arrange: Phát OTP và chọn một mã sai khác mã vừa phát.
        var harness = new RecoveryHarness();
        await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));
        var validOtp = Regex.Match(harness.EmailBody!, @"\b\d{6}\b").Value;
        var invalidOtp = validOtp == "000000" ? "999999" : "000000";

        // Act: Nhập sai năm lần rồi thử nhập lại OTP đúng.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
                harness.Service.VerifyOtpAsync(
                    new VerifyEvidencePinRecoveryRequest(harness.UserId, invalidOtp)));
        }

        // Assert: Token bị khóa sau lần sai thứ năm và mã đúng cũng bị từ chối.
        Assert.AreEqual(5, harness.StoredToken?.AttemptCount);
        Assert.IsNotNull(harness.StoredToken?.UsedAt);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.VerifyOtpAsync(
                new VerifyEvidencePinRecoveryRequest(harness.UserId, validOtp)));
    }

    // Mục đích: xác nhận ranh giới 60 giây của OTP theo điều kiện hết hạn trong production code.
    [TestMethod]
    [TestCategory("UT235-04")]
    public async Task UT235_04_RequestAsyncVerifyOtpAsync_AtSixtySecondBoundary_RejectsExpiredOtp()
    {
        // Arrange: Phát OTP và tăng đồng hồ đúng 60 giây.
        var harness = new RecoveryHarness();
        await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));
        var otp = Regex.Match(harness.EmailBody!, @"\b\d{6}\b").Value;
        harness.Time.Advance(TimeSpan.FromSeconds(60));

        // Act: Xác minh OTP tại đúng mốc hết hạn.
        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.VerifyOtpAsync(
                new VerifyEvidencePinRecoveryRequest(harness.UserId, otp)));

        // Assert: Dịch vụ từ chối OTP hết hạn.
        StringAssert.Contains(exception.Message, "expired");
    }

    private sealed class RecoveryHarness
    {
        private readonly Mock<IUserRepository> _users = new();
        private readonly Mock<IAuthTokenRepository> _tokens = new();
        private readonly Mock<IEvidenceRepository> _evidence = new();
        private readonly Mock<IAuthUnitOfWork> _unitOfWork = new();
        private readonly Mock<IEmailSender> _emails = new();

        public RecoveryHarness()
        {
            Password.UserId = UserId;
            Password.PasswordHash = new BcryptPasswordHasher().Hash("123456");
            _users.Setup(repository => repository.FirstOrDefaultAsync(
                    It.IsAny<Expression<Func<AppUser, bool>>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AppUser
                {
                    AppUserId = UserId,
                    Email = "user@example.test",
                });
            _evidence.Setup(repository => repository.GetPasswordAsync(
                    UserId,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(Password);
            _tokens.Setup(repository => repository.FindLatestAsync(
                    UserId,
                    false,
                    "evidence_recovery",
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => StoredToken);
            _tokens.Setup(repository => repository.InvalidateAsync(
                    UserId,
                    false,
                    "evidence_recovery",
                    It.IsAny<DateTime>(),
                    It.IsAny<CancellationToken>()))
                .Callback<Guid, bool, string, DateTime, CancellationToken>(
                    (_, _, _, now, _) =>
                    {
                        if (StoredToken is not null) StoredToken.UsedAt = now;
                    })
                .Returns(Task.CompletedTask);
            _tokens.Setup(repository => repository.AddAsync(
                    It.IsAny<AuthToken>(),
                    It.IsAny<CancellationToken>()))
                .Callback<AuthToken, CancellationToken>(
                    (token, _) => StoredToken = token)
                .Returns(Task.CompletedTask);
            _emails.Setup(sender => sender.SendEmailAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .Callback<string, string, string, CancellationToken>(
                    (_, _, body, _) => EmailBody = body)
                .Returns(Task.CompletedTask);

            SetupUnitOfWork<(string Email, string Otp)>();
            SetupUnitOfWork<EvidencePinRecoveryVerificationResponse>();
            SetupUnitOfWork<EvidenceAccessStatusResponse>();

            Service = new EvidencePinRecoveryService(
                _users.Object,
                _tokens.Object,
                _evidence.Object,
                _unitOfWork.Object,
                new VerificationHasherStub(),
                new BcryptPasswordHasher(),
                _emails.Object,
                Time);
        }

        public Guid UserId { get; } = Guid.NewGuid();
        public EvidencePassword Password { get; } = new()
        {
            UserId = Guid.NewGuid(),
            IsEnabled = true,
        };
        public MutableTimeProvider Time { get; } = new();
        public EvidencePinRecoveryService Service { get; }
        public AuthToken? StoredToken { get; private set; }
        public string? EmailBody { get; private set; }

        private void SetupUnitOfWork<T>()
        {
            _unitOfWork.Setup(unit => unit.ExecuteAsync(
                    It.IsAny<string>(),
                    It.IsAny<Func<CancellationToken, Task<T>>>(),
                    It.IsAny<CancellationToken>()))
                .Returns<string, Func<CancellationToken, Task<T>>, CancellationToken>(
                    (_, operation, cancellationToken) => operation(cancellationToken));
        }

    }

    private sealed class MutableTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 11, 6, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }

    private sealed class VerificationHasherStub : IVerificationTokenHasher
    {
        public string HashOtp(Guid tokenId, string purpose, string code) =>
            Hash($"{tokenId:N}:{purpose}:{code}");

        public string HashRandomToken(string token) => Hash(token);

        public bool VerifyOtp(Guid tokenId, string purpose, string code, string expectedHash) =>
            string.Equals(HashOtp(tokenId, purpose, code), expectedHash, StringComparison.Ordinal);

        private static string Hash(string value) => Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }
}
