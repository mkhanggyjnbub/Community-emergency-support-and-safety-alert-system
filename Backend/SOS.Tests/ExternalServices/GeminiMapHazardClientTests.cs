using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.ExternalServices.Gemini;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.ExternalServices.Options;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class GeminiMapHazardClientTests
{
    [TestMethod]
    [TestCategory("UT363-01")]
    public async Task UT363_01_AnalyzeAsync_AnalyzeAsyncSendsImageAndStructuredSchemaAndParsesResult_AnalyzeAsyncSendsImageAndStructuredSchemaAndParsesResult()
    {
        const string responseJson = """
            {
              "candidates": [{
                "content": {
                  "parts": [{
                    "text": "{\"recommendation\":\"review\",\"suggestedRiskLevel\":\"high\",\"confidence\":0.8,\"needsHumanReview\":true,\"imageMatchesDescription\":true,\"visibleHazard\":true,\"evidenceQuality\":\"medium\",\"summary\":\"Further review is required.\",\"rationale\":\"The image is consistent with the description, but its location cannot be verified.\",\"flags\":[\"Location cannot be verified\"],\"observedEvidence\":[\"Water visibly covers the road surface\"],\"descriptionMatchBasis\":\"Visible standing water is consistent with the flooding description.\",\"riskLevelBasis\":\"The visible water may obstruct road traffic.\",\"recommendationBasis\":\"A human moderator should verify the reported location.\",\"limitations\":[\"The capture time and location cannot be verified\"]}"
                  }]
                }
              }]
            }
            """;
        var handler = new RecordingHandler(responseJson);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var client = new GeminiMapHazardClient(
            httpClient,
            Options.Create(new GeminiMapModerationOptions
            {
                Enabled = true,
                ApiKey = "test-key",
                Model = "test-model"
            }));

        var result = await client.AnalyzeAsync(new MapHazardAiRequest(
            "checkpoint", Guid.NewGuid(), "Flood", "Street flooding", "high",
            [new(10, 106)], DateTime.UtcNow, DateTime.UtcNow.AddHours(1),
            new MapHazardEvidenceImage([1, 2, 3], "image/jpeg")));

        Assert.AreEqual("review", result.Recommendation);
        Assert.AreEqual("high", result.SuggestedRiskLevel);
        Assert.AreEqual(0.8m, result.Confidence);
        Assert.IsTrue(result.ImageMatchesDescription);
        Assert.IsTrue(result.VisibleHazard);
        Assert.AreEqual("medium", result.EvidenceQuality);
        Assert.HasCount(1, result.ObservedEvidence!);
        StringAssert.Contains(result.RiskLevelBasis, "road traffic");
        Assert.HasCount(1, result.Limitations!);
        Assert.AreEqual("test-key", handler.ApiKey);
        StringAssert.EndsWith(handler.RequestUri, "models/test-model:generateContent");
        StringAssert.Contains(handler.RequestBody, "\"inlineData\"");
        StringAssert.Contains(handler.RequestBody, "\"data\":\"AQID\"");
        StringAssert.Contains(handler.RequestBody, "\"responseJsonSchema\"");
        StringAssert.Contains(handler.RequestBody, "\"observedEvidence\"");
        StringAssert.Contains(handler.RequestBody, "\"recommendationBasis\"");
        StringAssert.Contains(handler.RequestBody, "entire assessment in clear English");
    }

    [TestMethod]
    [TestCategory("UT363-03")]
    public async Task UT363_03_AnalyzeAsync_WhenProviderRejectsRequest_PreservesStatusAndSafeError()
    {
        const string responseJson = """
            {"error":{"code":400,"message":"Response schema is invalid.","status":"INVALID_ARGUMENT"}}
            """;
        var handler = new RecordingHandler(responseJson, HttpStatusCode.BadRequest);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var client = new GeminiMapHazardClient(
            httpClient,
            Options.Create(new GeminiMapModerationOptions
            {
                Enabled = true,
                ApiKey = "test-key",
                Model = "test-model"
            }));

        var exception = await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            client.AnalyzeAsync(new MapHazardAiRequest(
                "checkpoint", Guid.NewGuid(), "Flood", "Street flooding", "high",
                [new(10, 106)], DateTime.UtcNow, null,
                new MapHazardEvidenceImage([1, 2, 3], "image/jpeg"))));

        Assert.AreEqual(HttpStatusCode.BadRequest, exception.StatusCode);
        StringAssert.Contains(exception.Message, "HTTP 400");
        StringAssert.Contains(exception.Message, "INVALID_ARGUMENT");
        StringAssert.Contains(exception.Message, "Response schema is invalid.");
    }

    [TestMethod]
    [TestCategory("UT363-02")]
    public async Task UT363_02_AnalyzeAsync_WhenProviderIsTemporarilyUnavailable_RetriesAndReturnsResult()
    {
        const string successfulResponse = """
            {
              "candidates": [{"content":{"parts":[{"text":"{\"recommendation\":\"review\",\"suggestedRiskLevel\":\"low\",\"confidence\":0.7,\"needsHumanReview\":true,\"imageMatchesDescription\":false,\"visibleHazard\":false,\"evidenceQuality\":\"poor\",\"summary\":\"No clear hazard is visible.\",\"rationale\":\"The image does not show the reported hazard.\",\"flags\":[],\"observedEvidence\":[\"No clear obstruction is visible\"],\"descriptionMatchBasis\":\"The image does not match the submitted description.\",\"riskLevelBasis\":\"There is insufficient visual evidence to determine a hazard level.\",\"recommendationBasis\":\"A human moderator should verify the report.\",\"limitations\":[\"The reported location cannot be verified\"]}"}]}}]
            }
            """;
        var handler = new SequenceHandler(
            (HttpStatusCode.ServiceUnavailable,
                "{\"error\":{\"code\":503,\"message\":\"The model is overloaded.\",\"status\":\"UNAVAILABLE\"}}"),
            (HttpStatusCode.OK, successfulResponse));
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/")
        };
        var client = new GeminiMapHazardClient(
            httpClient,
            Options.Create(new GeminiMapModerationOptions
            {
                Enabled = true,
                ApiKey = "test-key",
                Model = "test-model"
            }));

        var result = await client.AnalyzeAsync(new MapHazardAiRequest(
            "checkpoint", Guid.NewGuid(), "Flood", "Street flooding", "high",
            [new(10, 106)], DateTime.UtcNow, null,
            new MapHazardEvidenceImage([1, 2, 3], "image/jpeg")));

        Assert.AreEqual("review", result.Recommendation);
        Assert.AreEqual(2, handler.RequestCount);
    }

    private sealed class RecordingHandler(
        string responseJson,
        HttpStatusCode statusCode = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? ApiKey { get; private set; }
        public string RequestBody { get; private set; } = string.Empty;
        public string RequestUri { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            ApiKey = request.Headers.GetValues("x-goog-api-key").Single();
            RequestUri = request.RequestUri?.ToString() ?? string.Empty;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseJson, System.Text.Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class SequenceHandler(
        params (HttpStatusCode StatusCode, string Body)[] responses) : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode StatusCode, string Body)> _responses = new(responses);

        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            var response = _responses.Dequeue();
            return Task.FromResult(new HttpResponseMessage(response.StatusCode)
            {
                Content = new StringContent(response.Body, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
