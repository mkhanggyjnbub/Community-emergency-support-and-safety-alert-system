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
    public async Task UserLogin_UsesDedicatedRouteAndServiceMethod()
    {
        var service = new Mock<IAuthService>(MockBehavior.Strict);
        var request = new UserLoginRequest { Username = "user@example.test", Password = "password" };
        var expected = Response("USER");
        using var cancellation = new CancellationTokenSource();
        service.Setup(s => s.UserLoginAsync(request, cancellation.Token)).ReturnsAsync(expected);

        var result = await new AuthController(service.Object).UserLogin(request, cancellation.Token);

        var body = (result.Result as OkObjectResult)?.Value as ApiResponse<LoginResponse>;
        Assert.AreSame(expected, body?.Data);
        Assert.AreEqual("login_user", Route(nameof(AuthController.UserLogin)));
        service.VerifyAll();
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task StaffLogin_UsesDedicatedRouteAndServiceMethod()
    {
        var service = new Mock<IAuthService>(MockBehavior.Strict);
        var request = new StaffLoginRequest { Username = "staff@example.test", Password = "password" };
        var expected = Response("STAFF");
        using var cancellation = new CancellationTokenSource();
        service.Setup(s => s.StaffLoginAsync(request, cancellation.Token)).ReturnsAsync(expected);

        var result = await new AuthController(service.Object).StaffLogin(request, cancellation.Token);

        var body = (result.Result as OkObjectResult)?.Value as ApiResponse<LoginResponse>;
        Assert.AreSame(expected, body?.Data);
        Assert.AreEqual("login_staff", Route(nameof(AuthController.StaffLogin)));
        service.VerifyAll();
        service.VerifyNoOtherCalls();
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
