using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OData;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
namespace SOS.Tests.Controllers;
[TestClass]
public sealed class ReportDetailEndpointTests
{
    [TestMethod]
    public async Task DetailRoute_ReturnsTheEnvelopeUsedByTheWebDialog()
    {
        var id = Guid.NewGuid();
        var reports = new Mock<IReportRepository>();
        reports.Setup(r => r.GetDetailAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new Report
        {
            ReportId = id, CheckpointId = Guid.NewGuid(), Reason = "Reason", Status = "pending",
            ReporterUserId = Guid.NewGuid(), ReporterUser = new AppUser { FullName = "Reporter" },
            Checkpoint = new Checkpoint { CheckpointName = "Tên trong DB", Status = "approved" },
            CreatedAt = DateTime.UtcNow
        });
        reports.Setup(r => r.GetStatusHistoryAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<SystemActivityLog>());
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication(); builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IReportService>(new ReportService(reports.Object, Mock.Of<ICommentRepository>(), TimeProvider.System, Mock.Of<IUserRepository>()));
        builder.Services.AddControllers().AddApplicationPart(typeof(ReportController).Assembly)
            .AddOData(o => o.Select().Filter().OrderBy().SetMaxTop(100).Count().Expand());
        await using var app = builder.Build();
        app.Use((context, next) => {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Role, "Administrator"), new Claim(AuthConstants.LoginTypeClaim, "STAFF")
            }, "Test")); return next(context);
        });
        app.UseAuthorization(); app.MapControllers(); await app.StartAsync();
        try {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var response = await client.GetAsync($"/api/report/{id}"); response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var data = json.RootElement.GetProperty("data");
            Assert.AreEqual(id, data.GetProperty("report").GetProperty("reportId").GetGuid());
            Assert.AreEqual("Tên trong DB", data.GetProperty("target").GetProperty("name").GetString());
            Assert.AreEqual("reviewing", data.GetProperty("allowedNextStatuses")[0].GetString());
        } finally { await app.StopAsync(); }
    }
}
