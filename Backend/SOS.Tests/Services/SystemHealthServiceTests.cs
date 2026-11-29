using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SystemHealthServiceTests
{
    [TestMethod]
    [TestCategory("UT053-01")]
    public async Task CanConnectToDatabaseAsync_DelegatesToRepository()
    {
        var repository = new DatabaseHealthRepositoryStub(true);
        var service = new SystemHealthService(repository);

        var connected = await service.CanConnectToDatabaseAsync();

        Assert.IsTrue(connected);
        Assert.AreEqual(1, repository.CallCount);
    }

    [TestMethod]
    [TestCategory("UT053-02")]
    public async Task CanConnectToDatabaseAsync_WhenDatabaseIsUnavailable_ReturnsFalse()
    {
        var repository = new DatabaseHealthRepositoryStub(false);

        var connected = await new SystemHealthService(repository).CanConnectToDatabaseAsync();

        Assert.IsFalse(connected);
        Assert.AreEqual(1, repository.CallCount);
    }

    [TestMethod]
    [TestCategory("UT053-03")]
    public async Task CanConnectToDatabaseAsync_WhenRepositoryFails_PropagatesException()
    {
        var repository = new DatabaseHealthRepositoryStub(false,
            new InvalidOperationException("health query failed"));

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            new SystemHealthService(repository).CanConnectToDatabaseAsync());

        Assert.AreEqual("health query failed", exception.Message);
        Assert.AreEqual(1, repository.CallCount);
    }

    private sealed class DatabaseHealthRepositoryStub(bool result, Exception? failure = null) : IDatabaseHealthRepository
    {
        public int CallCount { get; private set; }

        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            if (failure is not null) throw failure;
            return Task.FromResult(result);
        }
    }
}
