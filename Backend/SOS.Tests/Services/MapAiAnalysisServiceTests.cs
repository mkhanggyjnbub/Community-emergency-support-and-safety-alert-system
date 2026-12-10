using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Services.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class MapAiAnalysisServiceTests
{
    [TestMethod]
    [TestCategory("UT241-01")]
    public async Task UT241_01_GetOrAnalyzeAsync_GetOrAnalyzeAsyncAnalyzesPendingCheckpointAndStoresStructuredResult_GetOrAnalyzeAsyncAnalyzesPendingCheckpointAndStoresStructuredResult()
    {
        var targetId = Guid.NewGuid();
        var analysisId = Guid.NewGuid();
        var analysisRepository = new Mock<IMapAiAnalysisRepository>();
        analysisRepository
            .Setup(repository => repository.GetLatestAsync("checkpoint", targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((MapAiAnalysisData?)null);
        analysisRepository
            .Setup(repository => repository.CreateAsync(
                "checkpoint",
                targetId,
                It.IsAny<string>(),
                0.82m,
                "test-model|prompt-en-v1",
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((string targetType, Guid storedTargetId, string payload, decimal confidence, string model,
                DateTime createdAt, CancellationToken cancellationToken) =>
                new MapAiAnalysisData(
                    analysisId, "checkpoint", targetId, payload, confidence, model,
                    "unreviewed", null, createdAt));

        var checkpoints = new Mock<ICheckpointRepository>();
        checkpoints
            .Setup(repository => repository.GetDetailAsync(targetId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CheckpointData(
                targetId, Guid.NewGuid(), "Flooded street", "Water is above the curb",
                10.03, 105.78, "high", "pending", "photo.jpg", Guid.NewGuid(),
                Guid.NewGuid(), null, null, "Reporter", null, null,
                DateTime.UtcNow, DateTime.UtcNow, "public", DateTime.UtcNow.AddHours(6)));

        var aiClient = new Mock<IMapHazardAiClient>();
        aiClient.SetupGet(client => client.IsEnabled).Returns(true);
        aiClient.SetupGet(client => client.ModelVersion).Returns("test-model");
        aiClient
            .Setup(client => client.AnalyzeAsync(It.IsAny<MapHazardAiRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MapHazardAiResult(
                "review", "high", 0.82m, true, "Possible flooding report.",
                "The description is plausible but requires photo verification.", ["limited_evidence"],
                true, true, "medium", ["Water visibly covers the road surface."],
                "The visible water is consistent with the flooding description.",
                "The water depth is unclear, so high risk needs verification.",
                "Keep for human review because the hazard is visible but location is unverified.",
                ["Capture location and time cannot be verified from the image."]));
        var fileStorage = new Mock<IEvidenceFileStorage>();
        fileStorage
            .Setup(storage => storage.DownloadAsync(
                It.IsAny<Guid>(), "photo.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EvidenceFileContent([1, 2, 3], "image/jpeg"));

        var service = CreateService(aiClient, analysisRepository, checkpoints, fileStorage);

        var result = await service.GetOrAnalyzeAsync("checkpoint", targetId);

        Assert.AreEqual("completed", result.Status);
        Assert.AreEqual("review", result.Recommendation);
        Assert.AreEqual("high", result.SuggestedRiskLevel);
        Assert.AreEqual(0.82m, result.Confidence);
        Assert.IsTrue(result.VisibleHazard);
        Assert.IsTrue(result.ImageMatchesDescription);
        Assert.AreEqual("medium", result.EvidenceQuality);
        Assert.AreEqual("test-model|prompt-en-v1", result.ModelVersion);
        Assert.HasCount(1, result.Flags);
        Assert.HasCount(1, result.ObservedEvidence!);
        StringAssert.Contains(result.DescriptionMatchBasis, "consistent");
        StringAssert.Contains(result.RiskLevelBasis, "depth");
        StringAssert.Contains(result.RecommendationBasis, "human review");
        Assert.HasCount(1, result.Limitations!);
        aiClient.Verify(client => client.AnalyzeAsync(
            It.Is<MapHazardAiRequest>(request =>
                request.EvidenceImage != null
                && request.EvidenceImage.ContentType == "image/jpeg"
                && request.EvidenceImage.Bytes.Length == 3),
            It.IsAny<CancellationToken>()), Times.Once);
        analysisRepository.Verify(repository => repository.CreateAsync(
            "checkpoint", targetId, It.IsAny<string>(), 0.82m, "test-model|prompt-en-v1",
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT241-03")]
    public async Task UT241_03_GetOrAnalyzeAsync_WhenProviderDisabled_ReturnsManualReviewFallback()
    {
        var targetId = Guid.NewGuid();
        var aiClient = new Mock<IMapHazardAiClient>();
        aiClient.SetupGet(client => client.IsEnabled).Returns(false);
        var analysisRepository = new Mock<IMapAiAnalysisRepository>();
        analysisRepository
            .Setup(repository => repository.GetLatestAsync(
                "checkpoint", targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((MapAiAnalysisData?)null);
        var checkpoints = new Mock<ICheckpointRepository>();
        checkpoints
            .Setup(repository => repository.GetDetailAsync(targetId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PendingCheckpoint(targetId, Guid.NewGuid()));
        var service = CreateService(aiClient, analysisRepository, checkpoints);

        var result = await service.GetOrAnalyzeAsync("checkpoint", targetId);

        Assert.AreEqual("disabled", result.Status);
        Assert.IsTrue(result.NeedsHumanReview);
        aiClient.Verify(client => client.AnalyzeAsync(
            It.IsAny<MapHazardAiRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT241-02")]
    public async Task UT241_02_GetOrAnalyzeAsync_WhenCheckpointWasCreatedByStaff_DoesNotCallAi()
    {
        var targetId = Guid.NewGuid();
        var aiClient = new Mock<IMapHazardAiClient>();
        aiClient.SetupGet(client => client.IsEnabled).Returns(true);
        var checkpoints = new Mock<ICheckpointRepository>();
        checkpoints
            .Setup(repository => repository.GetDetailAsync(targetId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PendingCheckpoint(targetId, null));
        var analysisRepository = new Mock<IMapAiAnalysisRepository>();
        var service = CreateService(aiClient, analysisRepository, checkpoints);

        var result = await service.GetOrAnalyzeAsync("checkpoint", targetId);

        Assert.AreEqual("not_applicable", result.Status);
        analysisRepository.Verify(repository => repository.GetLatestAsync(
            It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        aiClient.Verify(client => client.AnalyzeAsync(
            It.IsAny<MapHazardAiRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT241-04")]
    public async Task UT241_04_GetOrAnalyzeAsync_WhenTargetIsDangerZone_RejectsTarget()
    {
        var service = CreateService(
            new Mock<IMapHazardAiClient>(),
            new Mock<IMapAiAnalysisRepository>(),
            new Mock<ICheckpointRepository>());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.GetOrAnalyzeAsync("danger_zone", Guid.NewGuid()));
    }

    private static CheckpointData PendingCheckpoint(Guid targetId, Guid? appUserId) =>
        new(
            targetId, Guid.NewGuid(), "Flooded street", "Water is above the curb",
            10.03, 105.78, "high", "pending", "photo.jpg", Guid.NewGuid(),
            appUserId, appUserId.HasValue ? null : Guid.NewGuid(), null, "Reporter", null, null,
            DateTime.UtcNow, DateTime.UtcNow, "public", DateTime.UtcNow.AddHours(6));

    private static MapAiAnalysisService CreateService(
        Mock<IMapHazardAiClient> aiClient,
        Mock<IMapAiAnalysisRepository> analysisRepository,
        Mock<ICheckpointRepository> checkpoints,
        Mock<IEvidenceFileStorage>? fileStorage = null) =>
        new(
            aiClient.Object,
            analysisRepository.Object,
            checkpoints.Object,
            Mock.Of<IDangerousRouteRepository>(),
            (fileStorage ?? new Mock<IEvidenceFileStorage>()).Object,
            TimeProvider.System,
            NullLogger<MapAiAnalysisService>.Instance);
}
