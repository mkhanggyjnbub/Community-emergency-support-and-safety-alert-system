using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.DAL.ExternalServices.Security;
using SOS.BLL.DTOs.Auth;
using SOS.Shared.Options;
using SOS.Shared.Responses;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class AuthControllerSessionTests
{
    [TestMethod]
    [DataRow("USER", "Customer", DisplayName = "UT168_05_Session_WithValidClaims_ReturnsLoginTypeAndRoleUSERCustomer")]
    [DataRow("USER", "Supporter", DisplayName = "UT168_06_Session_WithValidClaims_ReturnsLoginTypeAndRoleUSERSupporter")]
    [DataRow("STAFF", "Administrator", DisplayName = "UT168_02_Session_WithValidClaims_ReturnsLoginTypeAndRoleSTAFFAdministrator")]
    [DataRow("STAFF", "MapModerator", DisplayName = "UT168_04_Session_WithValidClaims_ReturnsLoginTypeAndRoleSTAFFMapModerator")]
    [DataRow("STAFF", "Dispatcher", DisplayName = "UT168_03_Session_WithValidClaims_ReturnsLoginTypeAndRoleSTAFFDispatcher")]
    public void Session_WithValidClaims_ReturnsLoginTypeAndRole(string loginType, string role)
    {
        var userId = Guid.NewGuid();
        var controller = CreateController(
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("login_type", loginType),
            new Claim(ClaimTypes.Role, role));

        var result = controller.Session().Result as OkObjectResult;
        var response = result?.Value as ApiResponse<SessionResponse>;

        Assert.IsNotNull(response);
        Assert.IsTrue(response.Success);
        Assert.AreEqual(userId, response.Data?.UserId);
        Assert.AreEqual(loginType, response.Data?.LoginType);
        Assert.AreEqual(role, response.Data?.Role);
    }

    [TestMethod]
    [TestCategory("UT168-07")]
    public void UT168_07_Session_WithoutRole_ReturnsUnauthorized()
    {
        var controller = CreateController(
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim("login_type", "USER"));

        Assert.IsInstanceOfType<UnauthorizedObjectResult>(controller.Session().Result);
    }

    [TestMethod]
    [TestCategory("UT168-01")]
    public void UT168_01_Session_WithIssuedJwt_UsesTheRoleClaimWrittenByBackend()
    {
        var provider = new JwtAccessTokenProvider(Options.Create(new JwtOptions
        {
            Key = new string('k', 32),
            Issuer = "test-issuer",
            Audience = "test-audience"
        }), TimeProvider.System);
        var sessionId = Guid.NewGuid();
        var token = provider.Create(Guid.NewGuid(), "MapModerator", "STAFF", "staff@example.test", sessionId);
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token.Value).Claims.ToArray();
        Assert.AreEqual(sessionId.ToString(), claims.Single(c => c.Type == "sid").Value);
        Assert.IsTrue(token.ExpiresAt <= DateTime.UtcNow.AddMinutes(16));
        var controller = CreateController(claims);

        var result = controller.Session().Result as OkObjectResult;
        var response = result?.Value as ApiResponse<SessionResponse>;
        Assert.AreEqual("MapModerator", response?.Data?.Role);
        Assert.AreEqual("STAFF", response?.Data?.LoginType);
    }

    private static AuthController CreateController(params Claim[] claims) => new(null!)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
            }
        }
    };
}
