using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Security;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class GoogleIdentityVerifierTests
{
    [TestMethod]
    public async Task MissingAudienceFailsClosed()
    {
        var verifier = new GoogleIdentityVerifier(Options.Create(new GoogleAuthOptions()));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => verifier.VerifyAsync("token"));
    }

    [TestMethod]
    public async Task MalformedTokenIsRejected()
    {
        var verifier = new GoogleIdentityVerifier(Options.Create(new GoogleAuthOptions { ClientIds = ["web-client"] }));
        await Assert.ThrowsExactlyAsync<InvalidJwtException>(() => verifier.VerifyAsync("not-a-jwt"));
    }
}
