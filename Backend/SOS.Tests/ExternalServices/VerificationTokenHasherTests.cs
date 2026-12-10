using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Security;
using SOS.Shared.Options;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class VerificationTokenHasherTests
{
    [TestMethod]
    [TestCategory("UT371-02")]
    public void UT371_02_HashOtp_OtpUsesHmacSha256WithChallengeContextAndBackendKey_OtpUsesHmacSha256WithChallengeContextAndBackendKey()
    {
        var key = new string('s', 32);
        var hasher = Create(key);
        var id = Guid.NewGuid();
        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),
            Encoding.UTF8.GetBytes($"{id:N}:otp:123456")));
        Assert.AreEqual(expected, hasher.HashOtp(id, "otp", "123456"));
        Assert.IsTrue(hasher.VerifyOtp(id, "otp", "123456", expected));
        Assert.IsFalse(hasher.VerifyOtp(id, "otp", "123457", expected));
        Assert.AreNotEqual(expected, hasher.HashOtp(Guid.NewGuid(), "otp", "123456"));
        Assert.AreNotEqual(expected, hasher.HashOtp(id, "email_verification", "123456"));
        Assert.AreNotEqual(expected, Create(new string('t', 32)).HashOtp(id, "otp", "123456"));
    }

    [TestMethod]
    [TestCategory("UT371-03")]
    public void UT371_03_HashOtp_RandomTokenUsesSha256AndFitsExistingColumn_RandomTokenUsesSha256AndFitsExistingColumn()
    {
        var hash = Create(new string('s', 32)).HashRandomToken("high-entropy-token");
        Assert.AreEqual(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("high-entropy-token"))), hash);
        Assert.AreEqual(64, hash.Length);
    }

    [TestMethod]
    [TestCategory("UT371-01")]
    public void UT371_01_HashOtp_MissingDedicatedKeyDerivesDistinctOtpKeyFromBackendSecret_MissingDedicatedKeyDerivesDistinctOtpKeyFromBackendSecret()
    {
        var hasher = Create(null);
        var id = Guid.NewGuid();
        Assert.IsTrue(hasher.VerifyOtp(id, "otp", "123456", hasher.HashOtp(id, "otp", "123456")));
        Assert.AreNotEqual(Create(new string('k', 32)).HashOtp(id, "otp", "123456"), hasher.HashOtp(id, "otp", "123456"));
        Assert.ThrowsExactly<InvalidOperationException>(() => Create("short"));
    }

    private static VerificationTokenHasher Create(string? key) => new(
        Options.Create(new JwtOptions { Key = new string('k', 32) }),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AuthSecurity:OtpHmacKey"] = key }).Build());
}
