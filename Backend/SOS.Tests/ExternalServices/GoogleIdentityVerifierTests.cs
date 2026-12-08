using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Security;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class GoogleIdentityVerifierTests
{
    [TestMethod]
    [TestCategory("UT370-02")]
    public async Task UT370_02_GoogleIdentityVerifier_MissingAudienceFailsClosed_MissingAudienceFailsClosed()
    {
        var verifier = new GoogleIdentityVerifier(Options.Create(new GoogleAuthOptions()));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => verifier.VerifyAsync("token"));
    }

    [TestMethod]
    [TestCategory("UT370-01")]
    public async Task UT370_01_GoogleIdentityVerifier_MalformedTokenIsRejected_MalformedTokenIsRejected()
    {
        var verifier = new GoogleIdentityVerifier(Options.Create(new GoogleAuthOptions { ClientIds = ["web-client"] }));
        await Assert.ThrowsExactlyAsync<InvalidJwtException>(() => verifier.VerifyAsync("not-a-jwt"));
    }
}
