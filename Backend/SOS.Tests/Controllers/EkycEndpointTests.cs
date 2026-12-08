using System.Net;
using System.Net.Http.Json;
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
using SOS.API.Configurations;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Ekyc;
using SOS.Shared.Constants;
namespace SOS.Tests.Controllers;
[TestClass]
[TestCategory("Integration")]
public sealed class EkycEndpointTests
{
    [TestMethod]
    public async Task RoutesBindOwnerFromClaimsAndProtectAdministrativeDecisions()
    {
        var user = Guid.NewGuid(); var foreign = Guid.NewGuid(); var requestId = Guid.NewGuid();
        var service = new Mock<IEkycService>();
        service.Setup(s=>s.GetAsync(user,foreign,It.IsAny<CancellationToken>())).ThrowsAsync(new KeyNotFoundException("Verification not found."));
        service.Setup(s=>s.CreateAsync(user,It.IsAny<CreateEkycSession>(),It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EkycSessionResponse(Guid.NewGuid(),"Mock","draft","DemoOnly","demo_only",false,[],DateTime.UtcNow,null,null,"Demo only"));
        var builder=WebApplication.CreateBuilder();builder.Logging.ClearProviders();builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(service.Object);builder.Services.AddControllers().AddApplicationPart(typeof(EkycController).Assembly);
        builder.Services.AddAuthentication("EkycTest").AddScheme<AuthenticationSchemeOptions,TestAuth>("EkycTest",_=>{});
        builder.Services.AddAuthorization();builder.Services.AddRateLimiter(AuthRateLimitConfiguration.Configure);
        await using var app=builder.Build();app.UseAuthentication();app.UseAuthorization();app.UseRateLimiter();app.MapControllers();await app.StartAsync();
        try {
            using var client=new HttpClient { BaseAddress=new Uri(app.Urls.Single()) };
            using var anonymous=await client.GetAsync("/api/ekyc/sessions/latest");Assert.AreEqual(HttpStatusCode.Unauthorized,anonymous.StatusCode);
            client.DefaultRequestHeaders.Add("X-Owner",user.ToString());client.DefaultRequestHeaders.Add("X-Role","Customer");client.DefaultRequestHeaders.Add("X-Login","USER");
            using var other=await client.GetAsync($"/api/ekyc/sessions/{foreign}");Assert.AreEqual(HttpStatusCode.NotFound,other.StatusCode);
            using var review=await client.GetAsync("/api/ekyc/reviews");Assert.AreEqual(HttpStatusCode.NotFound,review.StatusCode);
            using var create=await client.PostAsJsonAsync("/api/ekyc/sessions",new { clientRequestId=requestId,consent=true,consentVersion="v1",userId=foreign });
            Assert.AreEqual(HttpStatusCode.OK,create.StatusCode);service.Verify(s=>s.CreateAsync(user,It.Is<CreateEkycSession>(r=>r.ClientRequestId==requestId),It.IsAny<CancellationToken>()),Times.Once);
            client.DefaultRequestHeaders.Remove("X-Role");client.DefaultRequestHeaders.Add("X-Role","Dispatcher");client.DefaultRequestHeaders.Remove("X-Login");client.DefaultRequestHeaders.Add("X-Login","STAFF");
            using var staff=await client.GetAsync("/api/ekyc/reviews");Assert.AreEqual(HttpStatusCode.NotFound,staff.StatusCode);
        } finally { await app.StopAsync(); }
    }
    public sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() {
            var owner=Request.Headers["X-Owner"].ToString();if(owner.Length==0)return Task.FromResult(AuthenticateResult.NoResult());
            var identity=new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,owner),new Claim(ClaimTypes.Role,Request.Headers["X-Role"].ToString()),new Claim(AuthConstants.LoginTypeClaim,Request.Headers["X-Login"].ToString())],"EkycTest");
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),"EkycTest")));
        }
    }
}
