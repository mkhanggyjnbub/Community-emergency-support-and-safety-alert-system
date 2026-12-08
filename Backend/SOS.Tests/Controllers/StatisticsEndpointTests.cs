using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
namespace SOS.Tests.Controllers;
[TestClass]
[TestCategory("Integration")]
public sealed class StatisticsEndpointTests
{
    [TestMethod]
    [DataRow("", "", 401)]
    [DataRow("Administrator", "STAFF", 200)]
    [DataRow("Administrator", "USER", 403)]
    [DataRow("Dispatcher", "STAFF", 403)]
    [DataRow("MapModerator", "STAFF", 403)]
    [DataRow("Supporter", "USER", 403)]
    public async Task Overview_OnlyAdministratorStaffCanAccess(string role, string loginType, int expected)
    {
        var service = new Mock<IStatisticsService>();
        service.Setup(s => s.GetOverviewAsync(It.IsAny<StatisticsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StatisticsOverview(new(new(2026,11,1),new(2026,11,4),"Asia/Ho_Chi_Minh",DateTime.UtcNow), []));
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuth>("Test", _ => {});
        builder.Services.AddAuthorization(); builder.Services.AddSingleton(service.Object);
        builder.Services.AddControllers().AddApplicationPart(typeof(StatisticsController).Assembly);
        await using var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization(); app.MapControllers(); await app.StartAsync();
        try {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            if (role.Length > 0) { client.DefaultRequestHeaders.Add("X-Test-Role", role); client.DefaultRequestHeaders.Add("X-Test-Login", loginType); }
            using var result = await client.GetAsync("/api/statistics"); Assert.AreEqual((HttpStatusCode)expected, result.StatusCode);
            service.Verify(s => s.GetOverviewAsync(It.IsAny<StatisticsRequest>(), It.IsAny<CancellationToken>()), expected == 200 ? Times.Once() : Times.Never());
            using var detail = await client.GetAsync("/api/statistics/logs");
            if (expected != 200) Assert.AreEqual((HttpStatusCode)expected, detail.StatusCode);
        } finally { await app.StopAsync(); }
    }
    public sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Test-Role"].ToString();
            if (role.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role), new Claim(AuthConstants.LoginTypeClaim, Request.Headers["X-Test-Login"].ToString())], "Test");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "Test")));
        }
    }
}
