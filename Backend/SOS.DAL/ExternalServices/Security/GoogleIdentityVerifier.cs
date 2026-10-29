using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Security;

public sealed class GoogleAuthOptions
{
    public string[] ClientIds { get; set; } = [];
}

public sealed class GoogleIdentityVerifier(IOptions<GoogleAuthOptions> options) : IGoogleIdentityVerifier
{
    public async Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken = default)
    {
        // Never allow a missing audience configuration to disable audience validation.
        if (options.Value.ClientIds.Length == 0 || options.Value.ClientIds.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Configure GoogleAuth:ClientIds before enabling Google sign-in.");
        var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
            new GoogleJsonWebSignature.ValidationSettings { Audience = options.Value.ClientIds }).WaitAsync(cancellationToken);
        var email = payload.Email ?? string.Empty;
        return new GoogleIdentity(payload.Subject, email, payload.Name, payload.EmailVerified,
            payload.EmailVerified && (email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(payload.HostedDomain)));
    }
}
