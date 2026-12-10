using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CredibilityLevelChangeServiceTests
{
    [TestMethod]
    [TestCategory("UT221-03")]
    public async Task UT221_03_NotifyIfLevelChangedAsync_SameLevel_DoesNotNotify()
    {
        var notifier = new Mock<ICredibilitySupportNotifier>();
        var service = CreateService(notifier.Object);

        var result = await service.NotifyIfLevelChangedAsync(Guid.NewGuid(), 51, 50);

        Assert.IsNull(result);
        notifier.Verify(item => item.NotifyCredibilityLevelChangedAsync(
            It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [TestMethod]
    [TestCategory("UT221-02")]
    public async Task UT221_02_NotifyIfLevelChangedAsync_CrossesIntoRestricted_NotifiesOnce()
    {
        var userId = Guid.NewGuid();
        var notifier = new Mock<ICredibilitySupportNotifier>();
        var service = CreateService(notifier.Object);

        var result = await service.NotifyIfLevelChangedAsync(userId, 50, 49);

        Assert.IsNotNull(result);
        Assert.AreEqual(CredibilityLevel.Warning, result.PreviousLevel);
        Assert.AreEqual(CredibilityLevel.Restricted, result.NewLevel);
        notifier.Verify(item => item.NotifyCredibilityLevelChangedAsync(
            userId, 50, 49, "Warning", "Restricted", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    [TestCategory("UT221-01")]
    public async Task UT221_01_NotifyIfLevelChangedAsync_CrossesBackToWarning_NotifiesOnce()
    {
        var userId = Guid.NewGuid();
        var notifier = new Mock<ICredibilitySupportNotifier>();
        var service = CreateService(notifier.Object);

        var result = await service.NotifyIfLevelChangedAsync(userId, 49, 50);

        Assert.IsNotNull(result);
        Assert.AreEqual(CredibilityLevel.Restricted, result.PreviousLevel);
        Assert.AreEqual(CredibilityLevel.Warning, result.NewLevel);
        notifier.Verify(item => item.NotifyCredibilityLevelChangedAsync(
            userId, 49, 50, "Restricted", "Warning", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static CredibilityLevelChangeService CreateService(
        ICredibilitySupportNotifier notifier) =>
        new(notifier, NullLogger<CredibilityLevelChangeService>.Instance);
}
