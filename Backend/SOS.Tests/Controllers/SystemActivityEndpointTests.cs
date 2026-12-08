using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SOS.API.Controllers;
using SOS.API.Middleware;
using SOS.BLL.DTOs.SystemLogs;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;
namespace SOS.Tests.Controllers;
[TestClass]
[TestCategory("Integration")]
public sealed class SystemActivityEndpointTests
{
    // UT144-02: Khách chưa đăng nhập không được đọc nhật ký hệ thống (Abnormal).
    [TestMethod]
    [TestCategory("UT144-02")]
    public async Task UT144_02_SystemActivity_AnonymousRequest_ReturnsUnauthorized()
        => await AssertSystemActivityAccessAsync(null, null, HttpStatusCode.Unauthorized);

    // UT144-04: Dispatcher đã đăng nhập STAFF vẫn không có quyền quản trị (Abnormal).
    [TestMethod]
    [TestCategory("UT144-04")]
    public async Task UT144_04_SystemActivity_Dispatcher_ReturnsForbidden()
        => await AssertSystemActivityAccessAsync("STAFF", "Dispatcher", HttpStatusCode.Forbidden);

    // UT144-05: MapModerator đã đăng nhập STAFF không được xem nhật ký (Abnormal).
    [TestMethod]
    [TestCategory("UT144-05")]
    public async Task UT144_05_SystemActivity_MapModerator_ReturnsForbidden()
        => await AssertSystemActivityAccessAsync("STAFF", "MapModerator", HttpStatusCode.Forbidden);

    // UT144-06: Supporter không có quyền xem nhật ký hệ thống (Abnormal).
    [TestMethod]
    [TestCategory("UT144-06")]
    public async Task UT144_06_SystemActivity_Supporter_ReturnsForbidden()
        => await AssertSystemActivityAccessAsync("STAFF", "Supporter", HttpStatusCode.Forbidden);

    // UT144-07: Customer không có quyền xem nhật ký hệ thống (Abnormal).
    [TestMethod]
    [TestCategory("UT144-07")]
    public async Task UT144_07_SystemActivity_Customer_ReturnsForbidden()
        => await AssertSystemActivityAccessAsync("STAFF", "Customer", HttpStatusCode.Forbidden);

    // UT144-08: Administrator đăng nhập STAFF được đọc danh sách nhật ký (Normal).
    [TestMethod]
    [TestCategory("UT144-08")]
    public async Task UT144_08_SystemActivity_AdministratorStaff_ReturnsOk()
        => await AssertSystemActivityAccessAsync("STAFF", "Administrator", HttpStatusCode.OK);

    // UT144-09: Vai trò Administrator với login type USER vẫn bị chặn (Abnormal).
    [TestMethod]
    [TestCategory("UT144-09")]
    public async Task UT144_09_SystemActivity_AdministratorUser_ReturnsForbidden()
        => await AssertSystemActivityAccessAsync("USER", "Administrator", HttpStatusCode.Forbidden);

    private static async Task AssertSystemActivityAccessAsync(string? loginType, string? role, HttpStatusCode expected)
    {
        // Arrange: Dựng endpoint HTTP với dịch vụ nhật ký giả và danh tính theo từng case.
        var service = new Mock<ISystemLogService>();
        service.Setup(s => s.ListAsync(null, null, null, null, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SystemLogList([], 0, 1, 20));
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(service.Object);
        builder.Services.AddControllers().AddApplicationPart(typeof(SystemLogController).Assembly);
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, EkycEndpointTests.TestAuth>("Test", _ => { });
        builder.Services.AddAuthorization(o => o.AddPolicy("StaffAccountManagement",
            p => p.RequireClaim(AuthConstants.LoginTypeClaim, "STAFF")));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            if (loginType is not null)
            {
                client.DefaultRequestHeaders.Add("X-Owner", Guid.NewGuid().ToString());
                client.DefaultRequestHeaders.Add("X-Login", loginType);
            }
            if (role is not null)
                client.DefaultRequestHeaders.Add("X-Role", role);

            // Act: Gửi yêu cầu xem nhật ký.
            var response = await client.GetAsync("/api/systemlog");

            // Assert: Mã HTTP phản ánh chính xác quyền của danh tính được cấp.
            Assert.AreEqual(expected, response.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }
    [TestMethod]
    public async Task MiddlewareRecordsFailureAndDeniedWithoutReadingPayloadOrBreakingOriginalResponse()
    {
        var logs=new Mock<ISystemLogService>();var actor=new Mock<IActivityContextAccessor>();var requestId=Guid.NewGuid();actor.SetupGet(a=>a.Current).Returns(new ActivityContext(Guid.NewGuid(),null,requestId));
        var services=new ServiceCollection();services.AddSingleton(logs.Object);services.AddSingleton(actor.Object);using var provider=services.BuildServiceProvider();
        foreach(var code in new[]{400,403,500}) {
            var http=new DefaultHttpContext {RequestServices=provider};http.Request.Method="POST";http.Request.Body=new MemoryStream(System.Text.Encoding.UTF8.GetBytes("PRIVATE CONTENT"));http.SetEndpoint(new Endpoint(_=>Task.CompletedTask,new EndpointMetadataCollection(new ControllerActionDescriptor {ControllerName="SosRequest",ActionName="Create"}),"test"));
            var middleware=new SystemActivityMiddleware(c=>{c.Response.StatusCode=code;return Task.CompletedTask;},provider.GetRequiredService<IServiceScopeFactory>(),NullLogger<SystemActivityMiddleware>.Instance);await middleware.InvokeAsync(http);
            logs.Verify(l=>l.RecordRequestAsync(It.Is<RecordActivityRequest>(r=>r.StatusCode==code && r.RequestId==requestId && r.ActionCode=="SOS_CREATE_REQUEST"),It.IsAny<CancellationToken>()),Times.Once);Assert.AreEqual(code,http.Response.StatusCode);Assert.AreEqual(0,http.Request.Body.Position);
        }
        logs.Setup(l=>l.RecordRequestAsync(It.IsAny<RecordActivityRequest>(),It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("storage offline"));
        var context=new DefaultHttpContext {RequestServices=provider};context.Request.Method="DELETE";context.SetEndpoint(new Endpoint(_=>Task.CompletedTask,new EndpointMetadataCollection(new ControllerActionDescriptor {ControllerName="Comments",ActionName="Delete"}),"test"));
        await new SystemActivityMiddleware(c=>{c.Response.StatusCode=403;return Task.CompletedTask;},provider.GetRequiredService<IServiceScopeFactory>(),NullLogger<SystemActivityMiddleware>.Instance).InvokeAsync(context);Assert.AreEqual(403,context.Response.StatusCode);
    }
}
