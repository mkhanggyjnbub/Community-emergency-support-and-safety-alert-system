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
    [TestMethod]
    public async Task RecoveryFlow_VerifiesSixtySecondOtp_AndReplacesPinOnce()
    {
        var harness = new RecoveryHarness();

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

    [TestMethod]
    public async Task VerifyOtp_AfterSixtySeconds_IsRejected()
    {
        var harness = new RecoveryHarness();
        await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));
        var otp = Regex.Match(harness.EmailBody!, @"\b\d{6}\b").Value;
        harness.Time.Advance(TimeSpan.FromSeconds(61));

        var exception = await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.VerifyOtpAsync(
                new VerifyEvidencePinRecoveryRequest(harness.UserId, otp)));

        StringAssert.Contains(exception.Message, "expired");
    }

    [TestMethod]
    public async Task VerifyOtp_WithWrongCode_PersistsTheFailedAttempt()
    {
        var harness = new RecoveryHarness();
        await harness.Service.RequestAsync(
            new RequestEvidencePinRecoveryRequest(harness.UserId));

        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            harness.Service.VerifyOtpAsync(
                new VerifyEvidencePinRecoveryRequest(harness.UserId, "000000")));

        Assert.AreEqual(1, harness.StoredToken?.AttemptCount);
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
