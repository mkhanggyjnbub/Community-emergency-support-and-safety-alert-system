using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class RouteRiskAnalysisServiceTests
{
    [TestMethod]
    [TestCategory("UT310-04")]
    public async Task UT310_04_AnalyzeAsync_WithoutHazards_ReturnsZeroLowRisk()
    {
        var repository = new RouteRiskRepositoryStub();
        var service = new RouteRiskAnalysisService(repository);

        var result = await service.AnalyzeAsync(CreateRoute());

        Assert.AreEqual(0, result.RiskScore);
        Assert.AreEqual("low", result.RiskLevel);
        Assert.AreEqual("rule-v1", result.ScoringVersion);
        Assert.HasCount(0, result.Warnings);
        Assert.AreEqual(50, repository.CheckpointDistanceMeters);
        Assert.AreEqual(20, repository.DangerousRouteBufferMeters);
    }

    [TestMethod]
    [TestCategory("UT310-03")]
    public async Task UT310_03_AnalyzeAsync_NearHighRiskCheckpoint_ReturnsExplainableWarning()
    {
        var checkpointId = Guid.NewGuid();
        var repository = new RouteRiskRepositoryStub
        {
            Hazards =
            [
                new RouteRiskHazardData(
                    "checkpoint",
                    checkpointId,
                    "Flooded junction",
                    "high",
                    10,
                    0)
            ]
        };
        var service = new RouteRiskAnalysisService(repository);

        var result = await service.AnalyzeAsync(CreateRoute());

        Assert.AreEqual(13.6, result.RiskScore);
        Assert.HasCount(1, result.Warnings);
        var warning = result.Warnings[0];
        Assert.AreEqual(checkpointId, warning.TargetId);
        Assert.AreEqual("checkpoint", warning.Type);
        Assert.AreEqual("high", warning.Severity);
        Assert.AreEqual(10, warning.DistanceMeters);
        Assert.IsNull(warning.OverlapMeters);
        StringAssert.Contains(warning.Message, "10 m");
    }

    [TestMethod]
    [TestCategory("UT310-01")]
    public async Task UT310_01_AnalyzeAsync_CriticalDangerZone_AppliesCriticalFloor()
    {
        var repository = new RouteRiskRepositoryStub
        {
            Hazards =
            [
                new RouteRiskHazardData(
                    "danger_zone",
                    Guid.NewGuid(),
                    "Landslide area",
                    "critical",
                    0,
                    1)
            ]
        };
        var service = new RouteRiskAnalysisService(repository);

        var result = await service.AnalyzeAsync(CreateRoute());

        Assert.AreEqual(70, result.RiskScore);
        Assert.AreEqual("critical", result.RiskLevel);
        Assert.IsNull(result.Warnings[0].DistanceMeters);
        Assert.AreEqual(1, result.Warnings[0].OverlapMeters);
    }

    [TestMethod]
    [TestCategory("UT310-02")]
    public async Task UT310_02_AnalyzeAsync_MultipleHazards_AddsContributionsAndOrdersWarnings()
    {
        var repository = new RouteRiskRepositoryStub
        {
            Hazards =
            [
                new RouteRiskHazardData(
                    "checkpoint", Guid.NewGuid(), "Checkpoint", "low", 50, 0),
                new RouteRiskHazardData(
                    "dangerous_route", Guid.NewGuid(), "Dangerous road", "high", 0, 250)
            ]
        };
        var service = new RouteRiskAnalysisService(repository);

        var result = await service.AnalyzeAsync(CreateRoute());

        Assert.AreEqual(23, result.RiskScore);
        Assert.AreEqual("medium", result.RiskLevel);
        Assert.AreEqual("dangerous_route", result.Warnings[0].Type);
        Assert.AreEqual("checkpoint", result.Warnings[1].Type);
    }

    private static MapDirectionData CreateRoute() => new(
        [new(10.0, 106.0), new(10.1, 106.1)],
        1500,
        600,
        []);

    private sealed class RouteRiskRepositoryStub : IRouteRiskRepository
    {
        public IReadOnlyList<RouteRiskHazardData> Hazards { get; init; } = [];
        public double CheckpointDistanceMeters { get; private set; }
        public double DangerousRouteBufferMeters { get; private set; }

        public Task<IReadOnlyList<RouteRiskHazardData>> GetHazardsAlongRouteAsync(
            IReadOnlyList<RouteRiskCoordinateData> coordinates,
            double checkpointDistanceMeters,
            double dangerousRouteBufferMeters,
            CancellationToken cancellationToken = default)
        {
            Assert.HasCount(2, coordinates);
            CheckpointDistanceMeters = checkpointDistanceMeters;
            DangerousRouteBufferMeters = dangerousRouteBufferMeters;
            return Task.FromResult(Hazards);
        }
    }
}
