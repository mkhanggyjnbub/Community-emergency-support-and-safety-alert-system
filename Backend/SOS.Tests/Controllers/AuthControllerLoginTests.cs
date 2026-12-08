using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class AuthControllerLoginTests
{
    [TestMethod]
    [DataRow("USER", DisplayName = "UT167_02_Login_LoginUsesSharedRouteAndPreservesAccountDomainUSER_LoginUsesSharedRouteAndPreservesAccountDomain")]
    [DataRow("STAFF", DisplayName = "UT167_01_Login_LoginUsesSharedRouteAndPreservesAccountDomainSTAFF_LoginUsesSharedRouteAndPreservesAccountDomain")]
    public async Task Login_UsesSharedRouteAndPreservesAccountDomain(string loginType)
    {
        var service = new Mock<IAuthService>(MockBehavior.Strict);
        var request = new LoginRequest { Username = "account@example.test", Password = "password", LoginType = loginType };
        var expected = Response(loginType);
        using var cancellation = new CancellationTokenSource();
        service.Setup(s => s.LoginAsync(request, cancellation.Token)).ReturnsAsync(expected);

        var result = await new AuthController(service.Object).Login(request, cancellation.Token);

        var body = (result.Result as OkObjectResult)?.Value as ApiResponse<LoginResponse>;
        Assert.AreSame(expected, body?.Data);
        Assert.AreEqual("login", Route(nameof(AuthController.Login)));
        service.VerifyAll();
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [DataRow("USER", DisplayName = "UT166_02_GoogleLogin_GoogleLoginUsesSharedRouteAndPreservesAccountDomainUSER_GoogleLoginUsesSharedRouteAndPreservesAccountDomain")]
    [DataRow("STAFF", DisplayName = "UT166_01_GoogleLogin_GoogleLoginUsesSharedRouteAndPreservesAccountDomainSTAFF_GoogleLoginUsesSharedRouteAndPreservesAccountDomain")]
    public async Task GoogleLogin_UsesSharedRouteAndPreservesAccountDomain(string loginType)
    {
        var service = new Mock<IAuthService>(MockBehavior.Strict);
        var request = new GoogleLoginRequest { IdToken = "verified-by-service", LoginType = loginType };
        var expected = Response(loginType);
        using var cancellation = new CancellationTokenSource();
        service.Setup(s => s.GoogleLoginAsync(request, cancellation.Token)).ReturnsAsync(expected);

        var result = await new AuthController(service.Object).GoogleLogin(request, cancellation.Token);

        var body = (result.Result as OkObjectResult)?.Value as ApiResponse<LoginResponse>;
        Assert.AreSame(expected, body?.Data);
        Assert.AreEqual("google", Route(nameof(AuthController.GoogleLogin)));
        service.VerifyAll();
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT167-03")]
    public void UT167_03_Login_SplitLoginRoutesAreNoLongerExposed_SplitLoginRoutesAreNoLongerExposed()
    {
        var routes = typeof(AuthController).GetMethods()
            .SelectMany(method => method.GetCustomAttributes<HttpPostAttribute>())
            .Select(route => route.Template).ToArray();
        foreach (var route in new[] { "login_user", "login_staff", "google_user", "google_staff" })
            CollectionAssert.DoesNotContain(routes, route);
    }

    private static string? Route(string method) => typeof(AuthController).GetMethod(method)!
        .GetCustomAttribute<HttpPostAttribute>()?.Template;

    private static LoginResponse Response(string type) => new()
    {
        Token = "test-token", UserId = Guid.NewGuid(), FullName = "Test account",
        Email = "account@example.test", Role = type == "USER" ? "Customer" : "Dispatcher",
        LoginType = type, ExpiresAt = DateTime.UtcNow.AddMinutes(15), RefreshToken = "test-refresh"
    };
}
