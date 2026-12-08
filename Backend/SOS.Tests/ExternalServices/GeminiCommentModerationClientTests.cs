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
    [DataRow("Đường này còn ngập không?", "", DisplayName = "UT362_01_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("SOS! Cần giúp ngay 🙏", "", DisplayName = "UT362_02_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("Cơ quan chức năng đã chặn đường để cứu hộ.", "", DisplayName = "UT362_03_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("dm may", "PROFANITY", DisplayName = "UT362_04_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("Bọn vùng X thấp kém, cấm chúng đến đây", "REGIONAL_DISCRIMINATION", DisplayName = "UT362_05_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("Hãy đánh chết người ở đó", "VIOLENCE_INCITEMENT", DisplayName = "UT362_06_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("Hãy bỏ phiếu cho đảng X", "POLITICAL_OFF_TOPIC", DisplayName = "UT362_07_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("asdfghjkl qwerty zxcvb", "MEANINGLESS", DisplayName = "UT362_08_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("Mua hàng giảm giá tại shop của tôi", "SPAM", DisplayName = "UT362_09_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("Tôi muốn bàn kết quả bóng đá", "OFF_TOPIC", DisplayName = "UT362_10_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("dm mua ngay hàng này", "PROFANITY,SPAM", DisplayName = "UT362_11_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    [DataRow("duong nay ngap ko ae", "", DisplayName = "UT362_12_AnalyzeAsync_ValidMockDecision_ParsesActionAndFlags")]
    public async Task Analyze_ParsesAllCategories(string content, string labels)
    {
        // Arrange: Chuẩn bị phản hồi kiểm duyệt giả lập hợp lệ.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh đọc đúng hành động, nhãn và cấu hình gửi.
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
    [DataRow("{}", DisplayName = "UT362_13_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("[]", DisplayName = "UT362_14_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("not json", DisplayName = "UT362_15_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"PRIORITY_REVIEW\",\"confidence\":0.5,\"reason\":\"Lý do\"}", DisplayName = "UT362_16_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[\"UNKNOWN\"],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_17_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_18_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[\"SPAM\"],\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_19_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":1.1,\"reason\":\"Lý do\"}", DisplayName = "UT362_20_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":-0.1,\"reason\":\"Lý do\"}", DisplayName = "UT362_21_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"reason\":\"Lý do\"}", DisplayName = "UT362_22_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\" \"}", DisplayName = "UT362_23_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":null,\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_24_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[1],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_25_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[\"SPAM\",\"SPAM\"],\"action\":\"HIDE\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_26_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\",\"extra\":true}", DisplayName = "UT362_27_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    [DataRow("{\"violation_flags\":[],\"action\":\"HIDE\",\"action\":\"ALLOW\",\"confidence\":0.9,\"reason\":\"Lý do\"}", DisplayName = "UT362_28_AnalyzeAsync_InvalidDecision_ThrowsJsonException")]
    public async Task Analyze_RejectsInvalidDecision(string decision)
    {
        // Arrange: Chuẩn bị JSON hoặc giá trị kiểm duyệt không hợp lệ.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối bằng JsonException.
        using var http = Http(new Handler(Envelope(decision)));
        await Assert.ThrowsAsync<JsonException>(() => Client(http).AnalyzeAsync(Request(), default));
    }

    [TestMethod]
    [DataRow("SAFETY", DisplayName = "UT362_29_AnalyzeAsync_UnfinishedOutput_ThrowsJsonException")]
    [DataRow("MAX_TOKENS", DisplayName = "UT362_30_AnalyzeAsync_UnfinishedOutput_ThrowsJsonException")]
    public async Task Analyze_RejectsBlockedOrTruncatedOutput(string finish)
    {
        // Arrange: Chuẩn bị phản hồi bị chặn hoặc bị cắt.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh không chấp nhận quyết định kiểm duyệt dở dang.
        using var http = Http(new Handler(Envelope(Allow, finish)));
        await Assert.ThrowsExactlyAsync<JsonException>(() => Client(http).AnalyzeAsync(Request(), default));
    }

    [TestMethod]
    [TestCategory("UT362-31")]
    public async Task UT362_31_AnalyzeAsync_ProviderRateLimit_HidesRawBody()
    {
        // Arrange: Chuẩn bị nhà cung cấp trả HTTP 429 kèm nội dung nhạy cảm.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ mã HTTP và không lộ nội dung phản hồi.
        using var http = Http(new Handler("test-key private data", HttpStatusCode.TooManyRequests));
        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => Client(http).AnalyzeAsync(Request(), default));
        Assert.AreEqual(HttpStatusCode.TooManyRequests, error.StatusCode);
        Assert.IsFalse(error.ToString().Contains("test-key"));
        Assert.IsFalse(error.ToString().Contains("private data"));
    }

    [TestMethod]
    [TestCategory("UT362-32")]
    public async Task UT362_32_AnalyzeAsync_TimeoutOrCancellation_StopsTransport()
    {
        // Arrange: Chuẩn bị phản hồi bị treo hoặc caller hủy.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh truyền hủy tới thao tác truyền tải.
        using var http = Http(new Handler(null));
        await Assert.ThrowsAsync<OperationCanceledException>(() => Client(http).AnalyzeAsync(Request(), default));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => Client(http).AnalyzeAsync(Request(), cancellation.Token));
    }

    [TestMethod]
    [TestCategory("UT362-33")]
    public async Task UT362_33_AnalyzeAsync_MissingInputOrKey_SkipsProvider()
    {
        // Arrange: Chuẩn bị nội dung rỗng hoặc thiếu khóa nhà cung cấp.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối trước khi gửi yêu cầu.
        var handler = new Handler(Envelope(Allow));
        using var http = Http(handler);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Client(http).AnalyzeAsync(Request() with { Content = "  " }, default));
        var client = new GeminiCommentModerationClient(http, Options.Create(new GeminiCommentModerationOptions()));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.AnalyzeAsync(Request(), default));
        Assert.IsNull(handler.Body);
    }

    [TestMethod]
    [TestCategory("UT362-34")]
    public async Task UT362_34_AnalyzeAsync_PrivateMetadata_RedactsBeforeSending()
    {
        // Arrange: Chuẩn bị bình luận có email, số điện thoại và dữ liệu riêng.
        // Act: Gọi AnalyzeAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh loại bỏ dữ liệu nhạy cảm trước khi gửi.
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
