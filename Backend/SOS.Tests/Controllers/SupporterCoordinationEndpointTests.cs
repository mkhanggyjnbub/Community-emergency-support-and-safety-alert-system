using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Services.Interfaces;
namespace SOS.Tests.Controllers;
[TestClass]
[TestCategory("Integration")]
public sealed class SupporterCoordinationEndpointTests
{
    [TestMethod]
    public async Task OnlyDispatchersCanListAndAssignAndSupporterOwnerComesFromClaims()
    {
        var service=new Mock<ISupporterCoordinationService>();var owner=Guid.NewGuid();var id=Guid.NewGuid();
        service.Setup(s=>s.ListAsync(null,null,null,1,20,It.IsAny<CancellationToken>())).ReturnsAsync(new SupporterList([],0,1,20));
        service.Setup(s=>s.AssignmentsAsync(null,owner,It.IsAny<CancellationToken>())).ReturnsAsync([]);
        service.Setup(s=>s.RespondAsync(owner,id,false,It.IsAny<CancellationToken>())).ReturnsAsync(new SupportAssignment(id,Guid.NewGuid(),owner,"Supporter","Requester","declined",DateTime.UtcNow,DateTime.UtcNow,10,106));
        var builder=WebApplication.CreateBuilder();builder.Logging.ClearProviders();builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(service.Object);builder.Services.AddControllers().AddApplicationPart(typeof(SupportersController).Assembly);
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions,EkycEndpointTests.TestAuth>("Test",_=>{});builder.Services.AddAuthorization();
        await using var app=builder.Build();app.UseAuthentication();app.UseAuthorization();app.MapControllers();await app.StartAsync();
        try {
            using var client=new HttpClient { BaseAddress=new Uri(app.Urls.Single()) };
            Assert.AreEqual(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/supporters")).StatusCode);
            client.DefaultRequestHeaders.Add("X-Owner",owner.ToString());client.DefaultRequestHeaders.Add("X-Login","STAFF");
            foreach(var role in new[]{"Administrator","MapModerator","Customer","Supporter"}) {
                client.DefaultRequestHeaders.Remove("X-Role");client.DefaultRequestHeaders.Add("X-Role",role);
                Assert.AreEqual(HttpStatusCode.Forbidden,(await client.GetAsync("/api/supporters")).StatusCode);
                Assert.AreEqual(HttpStatusCode.Forbidden,(await client.PostAsJsonAsync("/api/supporters/assignments",new { sosRequestId=Guid.NewGuid(),supporterId=owner,radiusKm=5 })).StatusCode);
            }
            client.DefaultRequestHeaders.Remove("X-Role");client.DefaultRequestHeaders.Add("X-Role","Dispatcher");
            Assert.AreEqual(HttpStatusCode.OK,(await client.GetAsync("/api/supporters")).StatusCode);
            Assert.AreEqual(HttpStatusCode.Forbidden,(await client.GetAsync("/api/support-assignments/me")).StatusCode);
            client.DefaultRequestHeaders.Remove("X-Role");client.DefaultRequestHeaders.Add("X-Role","Supporter");client.DefaultRequestHeaders.Remove("X-Login");client.DefaultRequestHeaders.Add("X-Login","USER");
            Assert.AreEqual(HttpStatusCode.OK,(await client.GetAsync("/api/support-assignments/me")).StatusCode);
            Assert.AreEqual(HttpStatusCode.OK,(await client.PostAsJsonAsync($"/api/support-assignments/{id}/respond",new {accept=false,userId=Guid.NewGuid()})).StatusCode);
            service.Verify(s=>s.RespondAsync(owner,id,false,It.IsAny<CancellationToken>()),Times.Once);
        } finally { await app.StopAsync(); }
    }
}
