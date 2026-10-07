using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Contracts.SosRequests;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SosRequestServiceTests
{
    [TestMethod]
    public async Task CloseAsync_ClosesOwnedRequestIdempotently()
    {
        var ownerUserId = Guid.NewGuid();
        var sosRequestId = Guid.NewGuid();
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest
            {
                SosRequestId = sosRequestId,
                RequesterUserId = ownerUserId,
                Status = "active",
                TriggeredAt = DateTime.UtcNow.AddMinutes(-5)
            }
        };
        var service = new SosRequestService(repository, new UserRepositoryStub());
        var closedAt = DateTimeOffset.UtcNow;

        var first = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest { ClosedAt = closedAt });
        var repeated = await service.CloseAsync(
            ownerUserId,
            sosRequestId,
            new CloseSosRequest { ClosedAt = closedAt.AddMinutes(1) });

        Assert.AreEqual("resolved", first.Status);
        Assert.AreEqual(first.ClosedAt, repeated.ClosedAt);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task CloseAsync_RejectsAnotherOwner()
    {
        var repository = new SosRequestRepositoryStub
        {
            Entity = new SosRequest
            {
                SosRequestId = Guid.NewGuid(),
                RequesterUserId = Guid.NewGuid(),
                Status = "active",
                TriggeredAt = DateTime.UtcNow
            }
        };
        var service = new SosRequestService(repository, new UserRepositoryStub());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CloseAsync(
                Guid.NewGuid(),
                repository.Entity.SosRequestId,
                new CloseSosRequest()));
    }

    private sealed class SosRequestRepositoryStub
        : GenericRepositoryStub<SosRequest>, ISosRequestRepository
    {
        public required SosRequest Entity { get; init; }
        public int SaveChangesCallCount { get; private set; }

        public Task<SosRequest?> GetByRequestIdAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<SosRequest?>(Entity);

        public Task<SosRequest?> GetForUpdateAsync(
            Guid sosRequestId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Entity.SosRequestId == sosRequestId ? Entity : null);

        public Task<(SosRequest Entity, bool Created)> AddIdempotentAsync(
            SosRequest entity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((entity, true));

        public override Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class UserRepositoryStub
        : GenericRepositoryStub<AppUser>, IUserRepository
    {
        public Task<IReadOnlyList<AppUser>> GetUsersAsync(string? role, string? status, string? search, bool? ekyc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<AppUser>>([]);
        public IQueryable<AppUser> GetUsersQuery() => Array.Empty<AppUser>().AsQueryable();
        public Task<AppUser?> GetDetailByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<AppUser?>(null);
    }

    private abstract class GenericRepositoryStub<TEntity>
        : IGenericRepository<TEntity> where TEntity : class
    {
        public virtual Task<TEntity?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<IReadOnlyList<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TEntity>>([]);

        public Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<TEntity?>(null);

        public Task<bool> ExistsAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<int> CountAsync(
            Expression<Func<TEntity, bool>>? predicate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task AddAsync(
            TEntity entity,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRangeAsync(
            IEnumerable<TEntity> entities,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Update(TEntity entity) { }

        public void Delete(TEntity entity) { }

        public void DeleteRange(IEnumerable<TEntity> entities) { }

        public virtual Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }
}
