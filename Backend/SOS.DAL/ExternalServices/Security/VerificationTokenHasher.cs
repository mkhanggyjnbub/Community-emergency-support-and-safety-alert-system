using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.Shared.Options;

namespace SOS.DAL.ExternalServices.Security;

public sealed class VerificationTokenHasher : IVerificationTokenHasher
{
    private readonly byte[] _key;

    public VerificationTokenHasher(IOptions<JwtOptions> jwtOptions, IConfiguration configuration)
    {
        var configuredKey = configuration["AuthSecurity:OtpHmacKey"];
        if (!string.IsNullOrEmpty(configuredKey))
        {
            _key = Encoding.UTF8.GetBytes(configuredKey);
            if (_key.Length < 32) throw new InvalidOperationException("AuthSecurity:OtpHmacKey must contain at least 32 bytes.");
        }
        else
        {
            // Domain-separated derivation avoids requiring a new secret in existing deployments.
            _key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(jwtOptions.Value.Key),
                Encoding.UTF8.GetBytes("SOS:OTP:HMAC-SHA256:v1"));
        }
    }

    public string HashOtp(Guid tokenId, string purpose, string code) => Convert.ToHexStringLower(
        HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{tokenId:N}:{purpose}:{code}")));

    public bool VerifyOtp(Guid tokenId, string purpose, string code, string expectedHash) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(HashOtp(tokenId, purpose, code)),
            Encoding.UTF8.GetBytes(expectedHash));

    public string HashRandomToken(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
