using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AutomatedViolationDetectionServiceTests
{
    [TestMethod]
    public async Task EvaluateSosCreatedAsync_BelowThreshold_DoesNotApplyPenalty()
    {
        var repository = new Mock<IAutomatedViolationDetectionRepository>();
        repository.Setup(item => item.CountSosRequestsAsync(
                It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);
        var enforcement = new Mock<IViolationEnforcementService>();
        var service = Create(repository, enforcement);

        await service.EvaluateSosCreatedAsync(
            Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);

        enforcement.Verify(item => item.ApplyAutomaticAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task EvaluateSosCreatedAsync_AtThreshold_AppliesDailyIdempotentSpamPenalty()
    {
        var userId = Guid.NewGuid();
        var triggeredAt = new DateTime(2026, 11, 5, 4, 30, 0, DateTimeKind.Utc);
        var repository = new Mock<IAutomatedViolationDetectionRepository>();
        repository.Setup(item => item.CountSosRequestsAsync(
                userId, triggeredAt.AddMinutes(-10), triggeredAt, It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);
        var enforcement = new Mock<IViolationEnforcementService>();
        var service = Create(repository, enforcement);

        await service.EvaluateSosCreatedAsync(
            userId, Guid.NewGuid(), triggeredAt);

        enforcement.Verify(item => item.ApplyAutomaticAsync(
            userId,
            "CUSTOMER_SPAM_SOS",
            It.Is<string>(reason => reason.Contains("3 SOS requests within 10 minutes")),
            $"CUSTOMER_SPAM_SOS:{userId:N}:20261105",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ScanOverdueBehaviorAsync_AppliesOnlyDeterministicCandidateRules()
    {
        var now = new DateTime(2026, 11, 5, 5, 0, 0, DateTimeKind.Utc);
        var customerId = Guid.NewGuid();
        var supporterId = Guid.NewGuid();
        var sosId = Guid.NewGuid();
        var abandonedId = Guid.NewGuid();
        var repository = new Mock<IAutomatedViolationDetectionRepository>();
        repository.Setup(item => item.GetUnconfirmedSosCandidatesAsync(
                It.IsAny<DateTime>(), It.IsAny<DateTime>(), 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new UnconfirmedSosCandidate(sosId, customerId, now.AddHours(-25))]);
        repository.Setup(item => item.GetAbandonedRescueCandidatesAsync(
                It.IsAny<DateTime>(), It.IsAny<DateTime>(), 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new AbandonedRescueCandidate(abandonedId, supporterId, "en_route", now.AddHours(-1))]);
        var enforcement = new Mock<IViolationEnforcementService>();
        var service = Create(repository, enforcement);

        await service.ScanOverdueBehaviorAsync(now);

        enforcement.Verify(item => item.ApplyAutomaticAsync(
            customerId, "CUSTOMER_NO_CONFIRM", It.IsAny<string>(),
            $"CUSTOMER_NO_CONFIRM:{sosId:N}", It.IsAny<CancellationToken>()), Times.Once);
        enforcement.Verify(item => item.ApplyAutomaticAsync(
            supporterId, "SUPPORTER_ABANDON_MISSION", It.IsAny<string>(),
            $"SUPPORTER_ABANDON_MISSION:{abandonedId:N}", It.IsAny<CancellationToken>()), Times.Once);
    }

    private static AutomatedViolationDetectionService Create(
        Mock<IAutomatedViolationDetectionRepository> repository,
        Mock<IViolationEnforcementService> enforcement) =>
        new(repository.Object, enforcement.Object,
            NullLogger<AutomatedViolationDetectionService>.Instance);
}
