using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Gemini;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Options;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class GeminiReportModerationClientTests
{
    private static readonly ReportModerationTarget Target = new(
        "comment", Guid.NewGuid(), "published", null, "Contact test@example.com");

    [TestMethod]
    [TestCategory("UT364-06")]
    public async Task UT364_06_GeminiReportModerationClient_AnalyzeSendsAllegationBehaviorAndRedactedOriginal_AnalyzeSendsAllegationBehaviorAndRedactedOriginal()
    {
        using var handler = new Provider(49.9m, "STOP");
        using var http = new HttpClient(handler) { BaseAddress = new("https://example.test/v1beta/") };

        var result = await Client(http).AnalyzeAsync("My allegation", "Spam", Target, default);

        Assert.AreEqual(49.9m, result.MatchScore);
        Assert.AreEqual(0.8m, result.Confidence);
        Assert.IsTrue(result.SufficientEvidence);
        Assert.AreEqual("behavior_not_observed", result.FindingCode);
        Assert.AreEqual("The reported behavior is not visible in the supplied record.", result.Explanation);
        Assert.AreEqual("provider-model", result.ModelVersion);
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    [DataRow(-1, "STOP", DisplayName = "UT364_01_GeminiReportModerationClient_AnalyzeRejectsInvalidOrIncompleteOutput1STOP_AnalyzeRejectsInvalidOrIncompleteOutput1STOP")]
    [DataRow(101, "STOP", DisplayName = "UT364_02_GeminiReportModerationClient_AnalyzeRejectsInvalidOrIncompleteOutput101STOP_AnalyzeRejectsInvalidOrIncompleteOutput101STOP")]
    [DataRow(25, "MAX_TOKENS", DisplayName = "UT364_03_GeminiReportModerationClient_RejectsInvalidOrIncompleteOutput25MAX_TOKENS")]
    public async Task Analyze_RejectsInvalidOrIncompleteOutput(int score, string finish)
    {
        using var handler = new Provider(score, finish);
        using var http = new HttpClient(handler) { BaseAddress = new("https://example.test/v1beta/") };

        await Assert.ThrowsExactlyAsync<JsonException>(() =>
            Client(http).AnalyzeAsync("My allegation", "Spam", Target, default));
    }

    [TestMethod]
    [DataRow("Không thấy vi phạm", DisplayName = "UT364_04_GeminiReportModerationClient_AnalyzeRejectsUnknownOrInconsistentFindingKhNgThYViPhM_AnalyzeRejectsUnknownOrInconsistentFindingKhNgThYViPhM")]
    [DataRow("more_evidence_needed", DisplayName = "UT364_05_GeminiReportModerationClient_RejectsUnknownOrInconsistentFindingMore_EvidenceNeeded")]
    public async Task Analyze_RejectsUnknownOrInconsistentFinding(string findingCode)
    {
        using var handler = new Provider(10, "STOP", findingCode);
        using var http = new HttpClient(handler) { BaseAddress = new("https://example.test/v1beta/") };

        await Assert.ThrowsExactlyAsync<JsonException>(() =>
            Client(http).AnalyzeAsync("My allegation", "Spam", Target, default));
    }

    private static GeminiReportModerationClient Client(HttpClient http) => new(http,
        Options.Create(new GeminiReportModerationOptions { ApiKey = "test-key", Model = "gemini-test" }));

    private sealed class Provider(decimal score, string finish, string findingCode = "behavior_not_observed") : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.AreEqual("https://example.test/v1beta/models/gemini-test:generateContent", request.RequestUri!.AbsoluteUri);
            Assert.AreEqual("test-key", request.Headers.GetValues("x-goog-api-key").Single());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            using var payload = JsonDocument.Parse(body.RootElement.GetProperty("contents")[0]
                .GetProperty("parts")[0].GetProperty("text").GetString()!);
            Assert.AreEqual("My allegation", payload.RootElement.GetProperty("reason").GetString());
            Assert.AreEqual("Spam", payload.RootElement.GetProperty("behavior").GetString());
            Assert.AreEqual("Contact [EMAIL]", payload.RootElement.GetProperty("targetContent").GetString());

            var assessment = JsonSerializer.Serialize(new
            {
                matchScore = score, confidence = 0.8m, sufficientEvidence = true, findingCode
            });
            var envelope = JsonSerializer.Serialize(new
            {
                modelVersion = "provider-model",
                candidates = new[] { new { finishReason = finish, content = new { parts = new[] { new { text = assessment } } } } }
            });
            return new(HttpStatusCode.OK) { Content = new StringContent(envelope) };
        }
    }
}
