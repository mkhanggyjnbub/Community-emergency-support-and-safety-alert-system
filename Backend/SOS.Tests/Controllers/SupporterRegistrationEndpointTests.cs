using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.SupporterRegistration;
using SOS.BLL.Services.Interfaces;
namespace SOS.Tests.Controllers;
[TestClass]
[TestCategory("Integration")]
public sealed class SupporterRegistrationEndpointTests
{
    [TestMethod]
    public async Task StaffReadAndAdminReviewPermissionsAreEnforced()
    {
        var service=new Mock<ISupporterRegistrationService>();var id=Guid.NewGuid();var actor=Guid.NewGuid();
        service.Setup(s=>s.ListAsync(It.IsAny<string?>(),It.IsAny<string?>(),1,20,It.IsAny<CancellationToken>())).ReturnsAsync(new SupporterRegistrationList([],0,1,20));
        service.Setup(s=>s.ReviewAsync(id,actor,true,"Eligibility verified",It.IsAny<CancellationToken>())).ReturnsAsync(new SupporterRegistrationResponse(id,"approved",null,DateTime.UtcNow,DateTime.UtcNow,null));
        var builder=WebApplication.CreateBuilder();builder.Logging.ClearProviders();builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(service.Object);builder.Services.AddControllers().AddApplicationPart(typeof(SupporterRegistrationController).Assembly);
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions,EkycEndpointTests.TestAuth>("Test",_=>{});builder.Services.AddAuthorization();
        await using var app=builder.Build();app.UseAuthentication();app.UseAuthorization();app.MapControllers();await app.StartAsync();
        try { using var client=new HttpClient { BaseAddress=new Uri(app.Urls.Single()) };
            client.DefaultRequestHeaders.Add("X-Owner",actor.ToString());client.DefaultRequestHeaders.Add("X-Role","Administrator");client.DefaultRequestHeaders.Add("X-Login","STAFF");
            using var list=await client.GetAsync("/api/supporter-registrations");Assert.AreEqual(HttpStatusCode.Forbidden,list.StatusCode);
            using var denied=await client.PostAsJsonAsync($"/api/supporter-registrations/{id}/approve",new {});Assert.AreEqual(HttpStatusCode.Forbidden,denied.StatusCode);
            client.DefaultRequestHeaders.Remove("X-Role");client.DefaultRequestHeaders.Add("X-Role","Dispatcher");
            using var approved=await client.PostAsJsonAsync($"/api/supporter-registrations/{id}/approve",new { reason="Eligibility verified" });Assert.AreEqual(HttpStatusCode.OK,approved.StatusCode);
            client.DefaultRequestHeaders.Remove("X-Role");client.DefaultRequestHeaders.Add("X-Role","Customer");client.DefaultRequestHeaders.Remove("X-Login");client.DefaultRequestHeaders.Add("X-Login","USER");
            using var user=await client.GetAsync("/api/supporter-registrations");Assert.AreEqual(HttpStatusCode.Forbidden,user.StatusCode);
            service.Verify(s=>s.ReviewAsync(id,actor,true,"Eligibility verified",It.IsAny<CancellationToken>()),Times.Once);
        } finally {await app.StopAsync();}
    }
}
