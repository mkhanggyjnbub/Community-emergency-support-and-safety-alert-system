using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Npgsql;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Options;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Database;
using SOS.DAL.ExternalServices.Gemini;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.ExternalServices.Options;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Integration;

[TestClass]
public sealed class CommentModerationIntegrationTests
{
    private string _connection = "";
    private string _schema = "";
    private readonly Guid _user = Guid.NewGuid();
    private readonly Guid _target = Guid.NewGuid();

    [TestInitialize]
    public async Task Initialize()
    {
        IntegrationTestEnvironment.EnsurePostgres();
        var connection = Environment.GetEnvironmentVariable("SOS_COMMENT_TEST_DATABASE")
            ?? Environment.GetEnvironmentVariable("SOS_AUTH_TEST_DATABASE");
        if (string.IsNullOrWhiteSpace(connection))
            Assert.Inconclusive("Set SOS_COMMENT_TEST_DATABASE to isolated localhost database sos_comment_test (with PostGIS).");
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.IsTrue(settings.Host is "localhost" or "127.0.0.1");
        Assert.IsTrue(settings.Database is "sos_comment_test" or "sos_auth_test");
        _schema = "comment_test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(settings.ConnectionString);
        await admin.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE SCHEMA {_schema}", admin);
        await create.ExecuteNonQueryAsync();
        settings.SearchPath = _schema + ",public";
        _connection = settings.ConnectionString;
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Database", "production_migration.sql"))) root = root.Parent;
        Assert.IsNotNull(root);
        var source = await File.ReadAllTextAsync(Path.Combine(root.FullName, "Database", "production_migration.sql"));
        var tables = string.Join('\n', new[] { "app_user", "checkpoint", "dangerous_route", "danger_zone", "comment", "report", "ai_analysis_result" }
            .Select(name => Regex.Match(source, $@"CREATE TABLE {name} \(.*?\n\);", RegexOptions.Singleline).Value))
            .Replace("uuidv7()", "gen_random_uuid()", StringComparison.Ordinal);
        await using var db = new NpgsqlConnection(_connection);
        await db.OpenAsync();
        await using var setup = new NpgsqlCommand(tables + """
            ALTER TABLE comment ADD FOREIGN KEY (author_user_id) REFERENCES app_user(app_user_id);
            ALTER TABLE ai_analysis_result ADD FOREIGN KEY (comment_id) REFERENCES comment(comment_id);
            """, db);
        await setup.ExecuteNonQueryAsync();
        await using var seed = new NpgsqlCommand("""
            INSERT INTO app_user (app_user_id, connection_code, user_type, email, full_name, status, google_sub, email_verified_at)
            VALUES (@user, 'TESTUSER', 'Customer', 'test@example.test', 'Test User', 'active', 'fixture-google-sub', now());
            INSERT INTO checkpoint (checkpoint_id, checkpoint_name, description, location, risk_level, status, created_by_app_user_id)
            VALUES (@target, 'Ngập đường', 'Ngập sâu', ST_SetSRID(ST_MakePoint(106, 10), 4326), 'high', 'approved', @user);
            INSERT INTO dangerous_route (route_id, route_name, description, path_geometry, risk_level, status, created_by_app_user_id)
            VALUES (@target, 'Ngập đường', 'Ngập sâu', ST_GeomFromText('LINESTRING(106 10,106.1 10.1)',4326), 'high', 'approved', @user);
            INSERT INTO danger_zone (zone_id, zone_name, description, created_type, boundary_geometry, risk_level, status, expires_at)
            VALUES (@target, 'Ngập đường', 'Ngập sâu', 'AUTOMATIC',
                ST_GeomFromText('POLYGON((106 10,107 10,107 11,106 10))',4326), 'high', 'approved', now() + interval '1 day');
            """, db);
        seed.Parameters.AddWithValue("user", _user);
        seed.Parameters.AddWithValue("target", _target);
        await seed.ExecuteNonQueryAsync();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        if (string.IsNullOrEmpty(_connection)) return;
        await using var connection = new NpgsqlConnection(_connection);
        await connection.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP SCHEMA {_schema} CASCADE", connection);
        await drop.ExecuteNonQueryAsync();
    }

    // Chức năng: tạo và xem bình luận checkpoint. Arrange: Gemini trả ALLOW.
    // Act: gọi API tạo rồi liệt kê. Assert: lưu audit và hiển thị bình luận được duyệt.
    [TestMethod]
    [TestCategory("UT107-52")]
    public Task UT107_52_CreateComment_CheckpointAllowed_PersistsAuditAndPublishes() =>
        AssertCreateAndListAsync("checkpoint", "ALLOW");

    // Chức năng: tạo và xem bình luận checkpoint. Arrange: Gemini trả HIDE.
    // Act: gọi API tạo rồi liệt kê. Assert: lưu audit nhưng không công khai bình luận.
    [TestMethod]
    [TestCategory("UT107-53")]
    public Task UT107_53_CreateComment_CheckpointHidden_PersistsAuditWithoutPublishing() =>
        AssertCreateAndListAsync("checkpoint", "HIDE");

    // Chức năng: tạo và xem bình luận tuyến nguy hiểm. Arrange: Gemini trả ALLOW.
    // Act: gọi API tạo rồi liệt kê. Assert: lưu audit và hiển thị bình luận được duyệt.
    [TestMethod]
    [TestCategory("UT107-54")]
    public Task UT107_54_CreateComment_RouteAllowed_PersistsAuditAndPublishes() =>
        AssertCreateAndListAsync("dangerous_route", "ALLOW");

    // Chức năng: tạo và xem bình luận tuyến nguy hiểm. Arrange: Gemini trả HIDE.
    // Act: gọi API tạo rồi liệt kê. Assert: lưu audit nhưng không công khai bình luận.
    [TestMethod]
    [TestCategory("UT107-55")]
    public Task UT107_55_CreateComment_RouteHidden_PersistsAuditWithoutPublishing() =>
        AssertCreateAndListAsync("dangerous_route", "HIDE");

    // Chức năng: tạo và xem bình luận vùng nguy hiểm. Arrange: Gemini trả ALLOW.
    // Act: gọi API tạo rồi liệt kê. Assert: lưu audit và hiển thị bình luận được duyệt.
    [TestMethod]
    [TestCategory("UT107-56")]
    public Task UT107_56_CreateComment_ZoneAllowed_PersistsAuditAndPublishes() =>
        AssertCreateAndListAsync("danger_zone", "ALLOW");

    // Chức năng: tạo và xem bình luận vùng nguy hiểm. Arrange: Gemini trả HIDE.
    // Act: gọi API tạo rồi liệt kê. Assert: lưu audit nhưng không công khai bình luận.
    [TestMethod]
    [TestCategory("UT107-57")]
    public Task UT107_57_CreateComment_ZoneHidden_PersistsAuditWithoutPublishing() =>
        AssertCreateAndListAsync("danger_zone", "HIDE");

    private async Task AssertCreateAndListAsync(string targetType, string action)
    {
        var handler = new GeminiHandler(action);
        await using var app = Host(handler);
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var created = await http.PostAsJsonAsync("/api/comments", new CreateCommentRequest(targetType, _target, "Đường ngập"));
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        var response = await created.Content.ReadFromJsonAsync<CommentResponse>();
        Assert.IsNotNull(response);
        Assert.AreEqual(action == "ALLOW" ? "published" : "hidden", response.Status);
        await using var db = Context();
        var comment = await db.Comments.SingleAsync();
        var analysis = await db.AiAnalysisResults.SingleAsync();
        Assert.AreEqual(comment.CommentId, analysis.CommentId);
        Assert.AreEqual("content_moderation", analysis.AnalysisType);
        Assert.AreEqual("gemini-test", analysis.ModelVersion);
        Assert.AreEqual(0.95m, analysis.ConfidenceScore);
        using var payload = JsonDocument.Parse(analysis.ResultPayload);
        Assert.AreEqual(action, payload.RootElement.GetProperty("action").GetString());
        using var sentContext = JsonDocument.Parse(handler.Body!);
        Assert.AreEqual("Ngập đường", sentContext.RootElement.GetProperty("name").GetString());
        Assert.AreEqual("Ngập sâu", sentContext.RootElement.GetProperty("description").GetString());
        var list = await http.GetFromJsonAsync<CommentListResponse>($"/api/comments?targetType={targetType}&targetId={_target}");
        Assert.IsNotNull(list);
        Assert.AreEqual(action == "ALLOW" ? 1 : 0, list.TotalCount);
        Assert.AreEqual(action == "ALLOW" ? 1 : 0, list.Items.Count);
        comment.Status = "deleted";
        await db.SaveChangesAsync();
        var deletedList = await http.GetFromJsonAsync<CommentListResponse>($"/api/comments?targetType={targetType}&targetId={_target}");
        Assert.AreEqual(0, deletedList!.TotalCount);
        Assert.AreEqual(1, await db.Comments.CountAsync());
        await app.StopAsync();
    }

    // Chức năng: kiểm duyệt bình luận sau lỗi Gemini. Arrange: Gemini trả dữ liệu không hợp lệ.
    // Act: tạo bình luận rồi chạy kiểm duyệt chờ. Assert: bình luận chuyển hidden và bản gửi lặp bị từ chối.
    [TestMethod]
    [TestCategory("UT107-58")]
    public async Task UT107_58_CreateComment_InvalidModerationOutput_PersistsThenHidesAfterReview()
    {
        var handler = new GeminiHandler("INVALID");
        await using var app = Host(handler);
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        var request = new CreateCommentRequest("checkpoint", _target, "Đường ngập");
        using var failed = await http.PostAsJsonAsync("/api/comments", request);
        Assert.AreEqual(HttpStatusCode.Created, failed.StatusCode);
        await using var db = Context();
        Assert.AreEqual("published", (await db.Comments.SingleAsync()).Status);
        Assert.AreEqual("pending", (await db.AiAnalysisResults.SingleAsync()).ModelVersion);
        var repository = new CommentRepository(db);
        var pending = await repository.GetPendingModerationAsync(20, default);
        Assert.HasCount(1, pending);
        Assert.IsTrue(await repository.CompletePendingModerationAsync(pending[0].AnalysisId,
            new CommentModerationAnalysis(new(["SPAM"], "HIDE", 0.95m, "Spam"), "gemini-test", DateTime.UtcNow), default));
        Assert.AreEqual("hidden", (await db.Comments.AsNoTracking().SingleAsync()).Status);
        Assert.AreEqual(1, await db.Comments.CountAsync());
        Assert.AreEqual(1, await db.AiAnalysisResults.CountAsync());
        using var duplicate = await http.PostAsJsonAsync("/api/comments", request);
        Assert.AreEqual(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var empty = await http.PostAsJsonAsync("/api/comments", request with { Content = "  " });
        Assert.AreEqual(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.AreEqual("INVALID_INPUT", (await empty.Content.ReadFromJsonAsync<CommentCreateErrorResponse>())!.Code);
        Assert.AreEqual(1, handler.Calls);
        await app.StopAsync();
    }

    // Chức năng: ghi audit kiểm duyệt cùng bình luận. Arrange: dữ liệu audit vượt giới hạn cột.
    // Act: lưu bình luận. Assert: transaction rollback cả bình luận và audit.
    [TestMethod]
    [TestCategory("UT107-59")]
    public async Task UT107_59_CreateComment_AuditInsertFails_RollsBackCommentAndAudit()
    {
        await using (var db = Context())
        {
            var repository = new CommentRepository(db);
            var invalid = new CommentModerationAnalysis(new([], "ALLOW", 0.95m, "Phù hợp"), new string('x', 101), DateTime.UtcNow);
            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => repository.CreateAsync(_user, "checkpoint", _target,
                null, "Đường ngập", DateTime.UtcNow, invalid, default));
        }
        await using var inspect = Context();
        Assert.AreEqual(0, await inspect.Comments.CountAsync());
        Assert.AreEqual(0, await inspect.AiAnalysisResults.CountAsync());
    }

    private SosDbContext Context() => new(new DbContextOptionsBuilder<SosDbContext>()
        .UseNpgsql(_connection, options => options.UseNetTopologySuite()).Options);

    private WebApplication Host(GeminiHandler handler)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddControllers().AddApplicationPart(typeof(CommentsController).Assembly);
        builder.Services.AddScoped(_ => Context());
        builder.Services.AddScoped<ICommentRepository, CommentRepository>();
        builder.Services.AddSingleton(Mock.Of<IReportService>());
        var credibility = new Mock<ICredibilityAccessService>();
        credibility.Setup(service => service.CheckAndReserveUsageAsync(
                _user, CredibilityFeatureCodes.CommentCreate,
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string featureCode, string requestId, CancellationToken _) =>
                new CredibilityAccessLease(
                    new CredibilityAccessDecision(featureCode, true, CredibilityAccessModes.Allow,
                        100, 0, CredibilityLevel.Excellent, "Comment creation is allowed."),
                    requestId, false));
        builder.Services.AddSingleton(credibility.Object);
        builder.Services.AddSingleton(Options.Create(new CommentRateLimitOptions()));
        var rate = new Mock<ICommentRateLimitStore>();
        rate.Setup(store => store.RenewAsync(It.IsAny<CommentRateLimitReservation>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome.Renewed));
        rate.Setup(store => store.CompleteAsync(It.IsAny<CommentRateLimitReservation>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.Completed));
        rate.Setup(store => store.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted,
                Reservation: new("u", "l", "d", "r")));
        builder.Services.AddSingleton(rate.Object);
        builder.Services.AddSingleton(new HttpClient(handler) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") });
        builder.Services.AddSingleton(Options.Create(new GeminiCommentModerationOptions { ApiKey = "test-key", Model = "gemini-test" }));
        builder.Services.AddSingleton<ICommentModerationClient, GeminiCommentModerationClient>();
        builder.Services.AddScoped<ICommentService, CommentService>();
        var app = builder.Build();
        app.Use((context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, _user.ToString()), new Claim(ClaimTypes.Role, "Customer"),
                new Claim(AuthConstants.LoginTypeClaim, AuthConstants.UserLoginType)], "Test"));
            return next(context);
        });
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }

    private sealed class GeminiHandler(string action) : HttpMessageHandler
    {
        public string Action { get; set; } = action;
        public int Calls { get; private set; }
        public string? Body { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            // Decode the JSON string so context assertions do not depend on serializer escaping.
            using var sent = JsonDocument.Parse(Body);
            Body = sent.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();
            var decision = Action == "INVALID" ? "{}" : JsonSerializer.Serialize(new CommentModerationDecision(
                Action == "HIDE" ? ["SPAM"] : [], Action, 0.95m, "Kiểm duyệt theo ngữ cảnh."));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = decision } } } } },
                modelVersion = "gemini-test"
            }) };
        }
    }
}
