namespace SOS.DAL.ExternalServices.Interfaces;

public sealed record GoogleIdentity(string Subject, string Email, string Name, bool EmailVerified, bool AuthoritativeEmail);

public interface IGoogleIdentityVerifier
{
    Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken = default);
}
