using System.Linq.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Staff;

namespace SOS.Tests.Services;

[TestClass]
public sealed class AccountManagementServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 29, 2, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task UserService_UpdateStatus_NormalizesAndPersistsStatus()
    {
        var user = CreateUser();
        var repository = new UserRepositoryStub([user]);
        var service = new UserService(repository, new TestTimeProvider(Now));

        var response = await service.UpdateStatusAsync(user.AppUserId, "SUSPENDED");

        Assert.AreEqual(AccountConstants.SuspendedStatus, user.Status);
        Assert.AreEqual(AccountConstants.SuspendedStatus, response.Status);
        Assert.AreEqual(Now.UtcDateTime, user.UpdatedAt);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task StaffService_Create_HashesPasswordAndRequiresPasswordChange()
    {
        var creatorId = Guid.NewGuid();
        var repository = new StaffRepositoryStub([]);
        var service = new StaffService(
            repository,
            new PasswordHasherStub(),
            new TestTimeProvider(Now));

        var response = await service.CreateAsync(
            creatorId,
            new CreateStaffRequest
            {
                StaffCode = " dispatch-01 ",
                Position = "dispatcher",
                AssignedArea = " District 1 ",
                Email = " DISPATCHER@EXAMPLE.COM ",
                PhoneNumber = " 0900000001 ",
                FullName = " Demo Dispatcher ",
                TemporaryPassword = "temporary-password"
            });

        var created = repository.Added;
        Assert.IsNotNull(created);
        Assert.AreEqual("DISPATCH-01", created.StaffCode);
        Assert.AreEqual(AccountConstants.DispatcherPosition, created.Position);
        Assert.AreEqual("dispatcher@example.com", created.Email);
        Assert.AreEqual("hashed:temporary-password", created.PasswordHash);
        Assert.AreEqual(creatorId, created.CreatedByStaffId);
        Assert.AreEqual(AccountConstants.ActiveStatus, created.Status);
        Assert.IsTrue(created.MustChangePassword);
        Assert.AreEqual(created.StaffId, response.StaffId);
        Assert.AreEqual(1, repository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task StaffService_UpdateStatus_RejectsSelfDisable()
    {
        var administrator = CreateStaff();
        var repository = new StaffRepositoryStub([administrator]);
        var service = new StaffService(
            repository,
            new PasswordHasherStub(),
            new TestTimeProvider(Now));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.UpdateStatusAsync(
                administrator.StaffId,
                administrator.StaffId,
                AccountConstants.SuspendedStatus));

        Assert.AreEqual(AccountConstants.ActiveStatus, administrator.Status);
        Assert.AreEqual(0, repository.SaveChangesCallCount);
    }

    [TestMethod]
    public async Task StaffService_Create_RejectsDuplicateEmail()
    {
        var existing = CreateStaff();
        var repository = new StaffRepositoryStub([existing]);
        var service = new StaffService(
            repository,
            new PasswordHasherStub(),
            new TestTimeProvider(Now));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateAsync(
                Guid.NewGuid(),
                new CreateStaffRequest
                {
                    StaffCode = "NEW-STAFF",
                    Position = AccountConstants.DispatcherPosition,
                    Email = existing.Email,
                    FullName = "New Staff",
                    TemporaryPassword = "temporary-password"
                }));

        Assert.IsNull(repository.Added);
    }

    private static AppUser CreateUser() => new()
    {
        AppUserId = Guid.NewGuid(),
        ConnectionCode = "USER-01",
        UserType = AccountConstants.CustomerUserType,
        Email = "user@example.com",
        FullName = "Test User",
        Status = AccountConstants.ActiveStatus,
        ContentTemplate = string.Empty,
        CreatedAt = Now.AddDays(-1).UtcDateTime,
        UpdatedAt = Now.AddDays(-1).UtcDateTime
    };

    private static Staff CreateStaff() => new()
    {
        StaffId = Guid.NewGuid(),
        StaffCode = "ADMIN-01",
        Position = AccountConstants.AdministratorPosition,
        Email = "admin@example.com",
        FullName = "Test Administrator",
        Status = AccountConstants.ActiveStatus,
        PasswordHash = "stored-hash",
        CreatedAt = Now.AddDays(-1).UtcDateTime,
        UpdatedAt = Now.AddDays(-1).UtcDateTime
    };

    private sealed class UserRepositoryStub(IReadOnlyList<AppUser> entities)
        : RepositoryStub<AppUser>(entities), IUserRepository;

    private sealed class StaffRepositoryStub(IReadOnlyList<Staff> entities)
        : RepositoryStub<Staff>(entities), IStaffRepository
    {
        public Staff? Added { get; private set; }

        public override Task AddAsync(
            Staff entity,
            CancellationToken cancellationToken = default)
        {
            Added = entity;
            return Task.CompletedTask;
        }
    }

    private abstract class RepositoryStub<TEntity>(IReadOnlyList<TEntity> entities)
        : IGenericRepository<TEntity> where TEntity : class
    {
        public int SaveChangesCallCount { get; private set; }

        public Task<TEntity?> GetByIdAsync(
            object[] keyValues,
            CancellationToken cancellationToken = default)
        {
            var id = keyValues.Single();
            var idProperty = typeof(TEntity).GetProperties()
                .First(property => property.Name.EndsWith("Id", StringComparison.Ordinal));
            return Task.FromResult(entities.FirstOrDefault(entity => Equals(idProperty.GetValue(entity), id)));
        }

        public Task<IReadOnlyList<TEntity>> GetAllAsync(
            CancellationToken cancellationToken = default) => Task.FromResult(entities);

        public Task<TEntity?> FirstOrDefaultAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entities.FirstOrDefault(predicate.Compile()));

        public Task<bool> ExistsAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(entities.Any(predicate.Compile()));

        public Task<int> CountAsync(
            Expression<Func<TEntity, bool>>? predicate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(predicate is null
                ? entities.Count
                : entities.Count(predicate.Compile()));

        public virtual Task AddAsync(
            TEntity entity,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AddRangeAsync(
            IEnumerable<TEntity> newEntities,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Update(TEntity entity) { }
        public void Delete(TEntity entity) { }
        public void DeleteRange(IEnumerable<TEntity> entitiesToDelete) { }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCallCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class PasswordHasherStub : IPasswordHasher
    {
        public bool Verify(string password, string? passwordHash) => true;
        public string Hash(string password) => $"hashed:{password}";
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
