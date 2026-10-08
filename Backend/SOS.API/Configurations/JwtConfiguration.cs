using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SOS.Shared.Options;

namespace SOS.API.Configurations;

internal static class JwtConfiguration
{
    public static JwtOptions ReadOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(JwtOptions.SectionName);
        var key = section[nameof(JwtOptions.Key)] ?? string.Empty;
        var issuer = section[nameof(JwtOptions.Issuer)] ?? string.Empty;
        var audience = section[nameof(JwtOptions.Audience)] ?? string.Empty;
        var expireDaysValue = section[nameof(JwtOptions.ExpireDays)];

        if (Encoding.UTF8.GetByteCount(key) < JwtOptions.MinimumKeyLengthBytes)
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.Key)} must contain at least {JwtOptions.MinimumKeyLengthBytes} bytes.");
        if (string.IsNullOrWhiteSpace(issuer))
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.Issuer)} is required.");
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.Audience)} is required.");
        if (!int.TryParse(expireDaysValue, out var expireDays) || expireDays is < 1 or > 30)
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.ExpireDays)} must be between 1 and 30.");

        return new JwtOptions
        {
            Key = key,
            Issuer = issuer,
            Audience = audience,
            ExpireDays = expireDays
        };
    }

    public static TokenValidationParameters CreateTokenValidationParameters(JwtOptions options) => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
        ValidateIssuer = true,
        ValidIssuer = options.Issuer,
        ValidateAudience = true,
        ValidAudience = options.Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = ClaimTypes.NameIdentifier,
        RoleClaimType = ClaimTypes.Role
    };
}
