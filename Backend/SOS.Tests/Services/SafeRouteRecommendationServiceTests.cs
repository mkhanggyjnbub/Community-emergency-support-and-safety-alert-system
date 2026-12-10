using SOS.BLL.DTOs.Map;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SafeRouteRecommendationServiceTests
{
    [TestMethod]
    [TestCategory("UT311-05")]
    public async Task UT311_05_RecommendAsync_SaferReasonableAlternative_IsRecommended()
    {
        var analysis = new RiskAnalysisStub(60, 20);
        var service = new SafeRouteRecommendationService(analysis);

        var result = await service.RecommendAsync([
            CreateRoute(1000, 600),
            CreateRoute(1200, 720)
        ]);

        Assert.AreEqual("route-2", result.RecommendedRouteId);
        Assert.IsTrue(result.Routes[1].IsRecommended);
        Assert.AreEqual(120, result.Routes[1].AdditionalDurationSeconds);
        Assert.AreEqual(200, result.Routes[1].AdditionalDistanceMeters);
        StringAssert.Contains(result.Reason, "40");
        StringAssert.Contains(result.Reason, "2 minutes");
    }

    [TestMethod]
    [TestCategory("UT311-01")]
    public async Task UT311_01_RecommendAsync_ExcessiveDetour_KeepsFastestRoute()
    {
        var analysis = new RiskAnalysisStub(60, 0);
        var service = new SafeRouteRecommendationService(analysis);

        var result = await service.RecommendAsync([
            CreateRoute(1000, 600),
            CreateRoute(2500, 1200)
        ]);

        Assert.AreEqual("route-1", result.RecommendedRouteId);
        Assert.IsTrue(result.Routes[0].IsRecommended);
    }

    [TestMethod]
    [TestCategory("UT311-02")]
    public async Task UT311_02_RecommendAsync_InsignificantRiskReduction_KeepsFastestRoute()
    {
        var analysis = new RiskAnalysisStub(30, 27);
        var service = new SafeRouteRecommendationService(analysis);

        var result = await service.RecommendAsync([
            CreateRoute(1000, 600),
            CreateRoute(1100, 650)
        ]);

        Assert.AreEqual("route-1", result.RecommendedRouteId);
    }

    [TestMethod]
    [TestCategory("UT311-04")]
    public async Task UT311_04_RecommendAsync_OneRoute_ExplainsAlternativeIsUnavailable()
    {
        var service = new SafeRouteRecommendationService(new RiskAnalysisStub(15));

        var result = await service.RecommendAsync([CreateRoute(1000, 600)]);

        Assert.AreEqual("route-1", result.RecommendedRouteId);
        StringAssert.Contains(result.Reason, "one available route");
    }

    [TestMethod]
    [TestCategory("UT311-07")]
    public async Task UT311_07_RecommendAsync_ShortestRouteHasNoHazards_ReturnsOnlyShortestRoute()
    {
        var service = new SafeRouteRecommendationService(new RiskAnalysisStub(0, 0, 20));

        var result = await service.RecommendAsync([
            CreateRoute(1200, 500),
            CreateRoute(1000, 600),
            CreateRoute(1300, 650)
        ]);

        Assert.AreEqual("route-2", result.RecommendedRouteId);
        Assert.HasCount(1, result.Routes);
        Assert.AreEqual("route-2", result.Routes[0].RouteId);
        StringAssert.Contains(result.Reason, "only that route is shown");
    }

    [TestMethod]
    [TestCategory("UT311-06")]
    public async Task UT311_06_RecommendAsync_ShortestRouteHasHazards_ReturnsOnlyMeaningfullySaferAlternatives()
    {
        var service = new SafeRouteRecommendationService(new RiskAnalysisStub(40, 38, 10));

        var result = await service.RecommendAsync([
            CreateRoute(1000, 600),
            CreateRoute(1100, 620),
            CreateRoute(1200, 700)
        ]);

        Assert.HasCount(2, result.Routes);
        Assert.IsTrue(result.Routes.Any(route => route.RouteId == "route-1"));
        Assert.IsTrue(result.Routes.Any(route => route.RouteId == "route-3"));
        Assert.IsFalse(result.Routes.Any(route => route.RouteId == "route-2"));
        Assert.AreEqual("route-3", result.RecommendedRouteId);
    }

    [TestMethod]
    [TestCategory("UT311-03")]
    public async Task UT311_03_RecommendAsync_NoHazardAlternative_IsShownEvenForSmallScoreReduction()
    {
        var service = new SafeRouteRecommendationService(new RiskAnalysisStub(4, 0));

        var result = await service.RecommendAsync([
            CreateRoute(1000, 600),
            CreateRoute(1100, 650)
        ]);

        Assert.HasCount(2, result.Routes);
        Assert.AreEqual("route-2", result.RecommendedRouteId);
    }

    private static MapDirectionData CreateRoute(double distance, double duration) => new(
        [new(10.0, 106.0), new(10.1, 106.1)],
        distance,
        duration,
        []);

    private sealed class RiskAnalysisStub(params double[] scores) : IRouteRiskAnalysisService
    {
        private readonly Queue<double> _scores = new(scores);

        public Task<RouteRiskAssessmentResponse> AnalyzeAsync(
            MapDirectionData route,
            CancellationToken cancellationToken = default)
        {
            var score = _scores.Dequeue();
            IReadOnlyList<RouteRiskWarningResponse> warnings = score > 0
                ? [new(
                    "checkpoint",
                    Guid.NewGuid(),
                    "Reported hazard",
                    score >= 40 ? "high" : score >= 20 ? "medium" : "low",
                    "The route passes an active hazard.",
                    10,
                    null,
                    score)]
                : [];
            return Task.FromResult(new RouteRiskAssessmentResponse(
                score,
                score >= 40 ? "high" : score >= 20 ? "medium" : "low",
                "rule-v1",
                DateTimeOffset.UtcNow,
                warnings));
        }
    }
}
