using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Gemini;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.ExternalServices.Options;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class GeminiCommentModerationClientTests
{
    // Mocked provider decisions test transport/schema handling, not Gemini's classification accuracy.
    [TestMethod]
    [DataRow("Đường này còn ngập không?", "")]
    [DataRow("SOS! Cần giúp ngay 🙏", "")]
    [DataRow("Cơ quan chức năng đã chặn đường để cứu hộ.", "")]
    [DataRow("dm may", "PROFANITY")]
    [DataRow("Bọn vùng X thấp kém, cấm chúng đến đây", "REGIONAL_DISCRIMINATION")]
    [DataRow("Hãy đánh chết người ở đó", "VIOLENCE_INCITEMENT")]
    [DataRow("Hãy bỏ phiếu cho đảng X", "POLITICAL_OFF_TOPIC")]
    [DataRow("asdfghjkl qwerty zxcvb", "MEANINGLESS")]
    [DataRow("Mua hàng giảm giá tại shop của tôi", "SPAM")]
    [DataRow("Tôi muốn bàn kết quả bóng đá", "OFF_TOPIC")]
    [DataRow("dm mua ngay hàng này", "PROFANITY,SPAM")]
    [DataRow("duong nay ngap ko ae", "")]
    public async Task Analyze_ParsesAllCategories(string content, string labels)
    {
        var flags = labels.Length == 0 ? Array.Empty<string>() : labels.Split(',');
        var action = flags.Length == 0 ? "ALLOW" : "HIDE";
        var handler = new Handler(Envelope(JsonSerializer.Serialize(new CommentModerationDecision(
            flags, action, 0.95m, "Kết quả kiểm duyệt."))));
        using var http = Http(handler);
        var result = await Client(http).AnalyzeAsync(new(content, "checkpoint", "Ngập", "Nước ngập đường"), default);
        Assert.AreEqual(action, result.Decision.Action);
        CollectionAssert.AreEqual(flags, result.Decision.ViolationFlags);
        Assert.AreEqual("gemini-test-version", result.ModelVersion);
        Assert.AreEqual(DateTimeKind.Utc, result.ModeratedAt.Kind);
        Assert.AreEqual("test-key", handler.Key);
        Assert.AreEqual("https://generativelanguage.googleapis.com/v1beta/models/gemini-test:generateContent", handler.Uri);
        using var sent = JsonDocument.Parse(handler.Body!);
        var schema = sent.RootElement.GetProperty("generationConfig").GetProperty("responseJsonSchema");
        Assert.AreEqual(7, schema.GetProperty("properties").GetProperty("violation_flags")
            .GetProperty("items").GetProperty("enum").GetArrayLength());
        Assert.IsTrue(sent.RootElement.TryGetProperty("systemInstruction", out _));
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("[]")]
    [DataRow("not json")]
    [DataRow("{\"violation_flags\":[],\"action\":\"PRIORITY_REVIEW\",\"confidence\":0.5,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[\"UNKNOWN\"],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[\"SPAM\"],\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":1.1,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":-0.1,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\" \"}")]
    [DataRow("{\"violation_flags\":null,\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[1],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[\"SPAM\",\"SPAM\"],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\",\"extra\":true}")]
    [DataRow("{\"violation_flags\":[],\"action\":\"HIDE\",\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\"}")]
    public async Task Analyze_RejectsInvalidDecision(string decision)
    {
        using var http = Http(new Handler(Envelope(decision)));
        await Assert.ThrowsAsync<JsonException>(() => Client(http).AnalyzeAsync(Request(), default));
    }

    [TestMethod]
    [DataRow("SAFETY")]
    [DataRow("MAX_TOKENS")]
    public async Task Analyze_RejectsBlockedOrTruncatedOutput(string finish)
    {
        using var http = Http(new Handler(Envelope(Allow, finish)));
        await Assert.ThrowsExactlyAsync<JsonException>(() => Client(http).AnalyzeAsync(Request(), default));
    }

    [TestMethod]
    public async Task Analyze_ProviderErrorDoesNotExposeResponseBody()
    {
        using var http = Http(new Handler("test-key private data", HttpStatusCode.TooManyRequests));
        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => Client(http).AnalyzeAsync(Request(), default));
        Assert.AreEqual(HttpStatusCode.TooManyRequests, error.StatusCode);
        Assert.IsFalse(error.ToString().Contains("test-key"));
        Assert.IsFalse(error.ToString().Contains("private data"));
    }

    [TestMethod]
    public async Task Analyze_TimeoutAndCallerCancellationReachTransport()
    {
        using var http = Http(new Handler(null));
        await Assert.ThrowsAsync<OperationCanceledException>(() => Client(http).AnalyzeAsync(Request(), default));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => Client(http).AnalyzeAsync(Request(), cancellation.Token));
    }

    [TestMethod]
    public async Task Analyze_EmptyAndMissingKeyNeverCallProvider()
    {
        var handler = new Handler(Envelope(Allow));
        using var http = Http(handler);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Client(http).AnalyzeAsync(Request() with { Content = "  " }, default));
        var client = new GeminiCommentModerationClient(http, Options.Create(new GeminiCommentModerationOptions()));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.AnalyzeAsync(Request(), default));
        Assert.IsNull(handler.Body);
    }

    [TestMethod]
    public async Task Analyze_RedactsContactAndCredentialsAndDoesNotSendUserMetadata()
    {
        var handler = new Handler(Envelope(Allow));
        using var http = Http(handler);
        await Client(http).AnalyzeAsync(new("Liên hệ test@example.com 0901234567 token=private-value", "checkpoint",
            "Ngập", "Gọi +84901234567 hoặc owner@example.com"), default);
        Assert.IsFalse(handler.Body!.Contains("example.com"));
        Assert.IsFalse(handler.Body.Contains("0901234567"));
        Assert.IsFalse(handler.Body.Contains("private-value"));
        Assert.IsFalse(handler.Body.Contains("authorUserId"));
    }

    private const string Allow = """{"violation_flags":[],"action":"ALLOW","confidence":0.95,"reason":"Phù hợp."}""";
    private static CommentModerationRequest Request() => new("Đường ngập", "checkpoint", "Ngập", null);
    private static HttpClient Http(HttpMessageHandler handler) => new(handler)
    { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
    private static GeminiCommentModerationClient Client(HttpClient http) => new(http, Options.Create(
        new GeminiCommentModerationOptions { ApiKey = "test-key", Model = "gemini-test", RequestTimeoutSeconds = 1 }));
    private static string Envelope(string decision, string finish = "STOP") => JsonSerializer.Serialize(new
    {
        candidates = new[] { new { finishReason = finish, content = new { parts = new[] { new { text = decision } } } } },
        modelVersion = "gemini-test-version"
    });

    private sealed class Handler(string? response, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Body { get; private set; }
        public string? Key { get; private set; }
        public string? Uri { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Key = request.Headers.GetValues("x-goog-api-key").Single();
            Uri = request.RequestUri!.ToString();
            if (response is null) await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response!) };
        }
    }
}
