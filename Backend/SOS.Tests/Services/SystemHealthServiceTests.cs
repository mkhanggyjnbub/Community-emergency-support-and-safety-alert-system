using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SystemHealthServiceTests
{
    [TestMethod]
    public async Task CanConnectToDatabaseAsync_DelegatesToRepository()
    {
        var repository = new DatabaseHealthRepositoryStub(true);
        var service = new SystemHealthService(repository);

        var connected = await service.CanConnectToDatabaseAsync();

        Assert.IsTrue(connected);
        Assert.AreEqual(1, repository.CallCount);
    }

    private sealed class DatabaseHealthRepositoryStub(bool result) : IDatabaseHealthRepository
    {
        public int CallCount { get; private set; }

        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(result);
        }
    }
}
