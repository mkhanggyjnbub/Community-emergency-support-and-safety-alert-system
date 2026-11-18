using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CredibilityAccessServiceTests
{
    [TestMethod]
    public async Task CheckAsync_ReadsCurrentDatabaseValueForEachDecision()
    {
        var user = ActiveUser(49);
        var repository = new Mock<ICredibilityRepository>();
        repository
            .Setup(item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        var service = CreateService(repository.Object);

        var first = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate);
        user.CredibilityScore = 50;
        var second = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate);

        Assert.IsFalse(first.IsAllowed);
        Assert.IsTrue(second.IsAllowed);
        repository.Verify(
            item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [TestMethod]
    public async Task EnsureAllowedAsync_DeniedDecision_ThrowsForbiddenException()
    {
        var user = ActiveUser(19);
        var repository = RepositoryFor(user);
        var service = CreateService(repository.Object);

        var exception = await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.EnsureAllowedAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate));

        Assert.AreEqual(CredibilityAccessErrorCodes.FeatureRestricted, exception.Code);
    }

    [TestMethod]
    public async Task CheckAsync_SuspendedUser_IsDenied()
    {
        var user = ActiveUser(100);
        user.SuspensionIsPermanent = true;
        var service = CreateService(RepositoryFor(user).Object);

        var result = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CredibilityView);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Deny, result.AccessMode);
    }

    [TestMethod]
    public async Task EnsureAllowedAsync_SuspendedUser_UsesStableAccountSuspendedCode()
    {
        var user = ActiveUser(100);
        user.SuspendedUntil = DateTime.UtcNow.AddHours(1);
        var service = CreateService(RepositoryFor(user).Object);

        var exception = await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.EnsureAllowedAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate));

        Assert.AreEqual(CredibilityAccessErrorCodes.AccountSuspended, exception.Code);
    }

    [TestMethod]
    public async Task GetCurrentAccessAsync_LoadsUserOnceAndReturnsEveryKnownFeature()
    {
        var user = ActiveUser(75);
        var repository = RepositoryFor(user);
        var service = CreateService(repository.Object);

        var result = await service.GetCurrentAccessAsync(user.AppUserId);

        Assert.AreEqual(CredibilityFeatureCodes.All.Count, result.Count);
        CollectionAssert.AreEquivalent(
            CredibilityFeatureCodes.All.ToArray(),
            result.Select(item => item.FeatureCode).ToArray());
        repository.Verify(
            item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task GetAccessStatusAsync_ReturnsSummaryAndAllFeatureDecisions()
    {
        var user = ActiveUser(35);
        var repository = RepositoryFor(user);
        var service = CreateService(repository.Object);

        var result = await service.GetAccessStatusAsync(user.AppUserId);

        Assert.AreEqual(35, result.Score);
        Assert.AreEqual(nameof(CredibilityLevel.Restricted), result.Level);
        Assert.AreEqual(50, result.RequiredScoreForFullAccess);
        Assert.AreEqual(CredibilityFeatureCodes.All.Count, result.Features.Count);
        Assert.IsFalse(result.Features.Single(item =>
            item.FeatureCode == CredibilityFeatureCodes.CommentCreate).IsAllowed);
        Assert.IsTrue(result.Features.Single(item =>
            item.FeatureCode == CredibilityFeatureCodes.SosTrigger).IsAllowed);
        Assert.AreEqual(
            CredibilityAccessModes.RateLimit,
            result.Features.Single(item =>
                item.FeatureCode == CredibilityFeatureCodes.ReportCreate).AccessMode);
        repository.Verify(
            item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    public async Task CheckAsync_MissingUser_ThrowsKeyNotFoundException()
    {
        var repository = new Mock<ICredibilityRepository>();
        repository
            .Setup(item => item.GetUserByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppUser?)null);
        var service = CreateService(repository.Object);

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.CheckAsync(Guid.NewGuid(), CredibilityFeatureCodes.CommentCreate));
    }

    private static CredibilityAccessService CreateService(ICredibilityRepository repository) =>
        new(repository, new CredibilityAccessPolicy());

    private static Mock<ICredibilityRepository> RepositoryFor(AppUser user)
    {
        var repository = new Mock<ICredibilityRepository>();
        repository
            .Setup(item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        return repository;
    }

    private static AppUser ActiveUser(int score) => new()
    {
        AppUserId = Guid.NewGuid(),
        CredibilityScore = score,
        Status = "active"
    };
}
