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
    public async Task AnalyzeAsync_SendsImageAndStructuredSchemaAndParsesResult()
    {
        const string responseJson = """
            {
              "candidates": [{
                "content": {
                  "parts": [{
                    "text": "{\"recommendation\":\"review\",\"suggestedRiskLevel\":\"high\",\"confidence\":0.8,\"needsHumanReview\":true,\"imageMatchesDescription\":true,\"visibleHazard\":true,\"evidenceQuality\":\"medium\",\"summary\":\"Cần kiểm tra thêm.\",\"rationale\":\"Ảnh phù hợp mô tả nhưng không xác minh được vị trí.\",\"flags\":[\"Không xác minh được vị trí\"]}"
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
        Assert.AreEqual("test-key", handler.ApiKey);
        StringAssert.EndsWith(handler.RequestUri, "models/test-model:generateContent");
        StringAssert.Contains(handler.RequestBody, "\"inlineData\"");
        StringAssert.Contains(handler.RequestBody, "\"data\":\"AQID\"");
        StringAssert.Contains(handler.RequestBody, "\"responseJsonSchema\"");
    }

    private sealed class RecordingHandler(string responseJson) : HttpMessageHandler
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
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, System.Text.Encoding.UTF8, "application/json")
            };
        }
    }
}
