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
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;
namespace SOS.Tests.Controllers;
[TestClass]
[TestCategory("Integration")]
public sealed class ReportDetailEndpointTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DetailRoute_ReturnsTheEnvelopeUsedByTheWebDialog(bool aiRejected)
    {
        var id = Guid.NewGuid();
        var reports = new Mock<IReportRepository>();
        var targetId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        reports.Setup(r => r.GetDetailAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new Report
        {
            ReportId = id, CheckpointId = aiRejected ? null : targetId,
            CommentId = aiRejected ? targetId : null, Reason = "Reason",
            Status = aiRejected ? "invalid" : "pending", ReviewedAt = aiRejected ? now : null,
            ReporterUserId = Guid.NewGuid(), ReporterUser = new AppUser { FullName = "Reporter" },
            Checkpoint = aiRejected ? null : new Checkpoint { CheckpointName = "Tên trong DB", Status = "approved" },
            Comment = aiRejected ? new Comment { Content = "Original comment", Status = "published" } : null,
            CreatedAt = now
        });
        if (aiRejected)
            reports.Setup(r => r.GetAiAnalysisAsync(id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ReportAiAnalysisData(49.9m, 0.9m, true, "Không thấy nội dung vi phạm.", "model", "reject", now));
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
            var statuses = data.GetProperty("allowedNextStatuses").EnumerateArray().Select(status => status.GetString()).ToArray();
            if (aiRejected)
            {
                Assert.AreEqual("Original comment", data.GetProperty("target").GetProperty("content").GetString());
                CollectionAssert.AreEqual(new[] { "pending" }, statuses);
                var analysis = data.GetProperty("aiAnalysis");
                Assert.AreEqual(49.9m, analysis.GetProperty("matchScore").GetDecimal());
                Assert.AreEqual("reject", analysis.GetProperty("recommendation").GetString());
                Assert.AreEqual("The stored assessment found little support for the reported behavior.",
                    analysis.GetProperty("explanation").GetString());
            }
            else
            {
                Assert.AreEqual("Tên trong DB", data.GetProperty("target").GetProperty("name").GetString());
                CollectionAssert.AreEqual(new[] { "valid", "invalid" }, statuses);
            }
        } finally { await app.StopAsync(); }
    }
}
