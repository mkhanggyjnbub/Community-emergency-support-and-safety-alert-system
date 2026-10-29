using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.ViolationBehaviors;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ViolationBehaviorServiceTests
{
    [TestMethod]
    public async Task CreateAsync_NormalizesAndPersistsDefinition()
    {
        var repository = new RepositoryStub();
        var service = new ViolationBehaviorService(repository);

        var result = await service.CreateAsync(new CreateViolationBehaviorDto(
            " false_sos_report ",
            " False SOS report ",
            " Deliberately creates a false emergency request. ",
            " HIGH "));

        Assert.AreEqual("FALSE_SOS_REPORT", result.BehaviorCode);
        Assert.AreEqual("False SOS report", result.BehaviorName);
        Assert.AreEqual("high", result.Severity);
        Assert.IsTrue(result.IsActive);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.IsNotNull(repository.Added);
    }

    [TestMethod]
    public async Task CreateAsync_WhenCodeExists_ReturnsConflict()
    {
        var repository = new RepositoryStub { CodeExists = true };
        var service = new ViolationBehaviorService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateAsync(new CreateViolationBehaviorDto(
                "FALSE_SOS_REPORT",
                "False SOS report",
                "Description",
                "high")));
    }

    [TestMethod]
    public async Task CreateAsync_WhenSeverityIsInvalid_ReturnsValidationFailure()
    {
        var service = new ViolationBehaviorService(new RepositoryStub());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateAsync(new CreateViolationBehaviorDto(
                "FALSE_SOS_REPORT",
                "False SOS report",
                "Description",
                "extreme")));
    }

    [TestMethod]
    public async Task GetAsync_NormalizesPagingAndMapsItems()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior, TotalCount = 1 };
        var service = new ViolationBehaviorService(repository);

        var result = await service.GetAsync(
            new ViolationBehaviorQueryDto(
                Search: " report ",
                Severity: " HIGH ",
                Audience: " CUSTOMER ",
                IsActive: true,
                PageNumber: 0,
                PageSize: 500),
            includeInactive: true);

        Assert.AreEqual(1, repository.RequestedPageNumber);
        Assert.AreEqual(100, repository.RequestedPageSize);
        Assert.AreEqual("report", repository.RequestedSearch);
        Assert.AreEqual("high", repository.RequestedSeverity);
        Assert.AreEqual("customer", repository.RequestedAudience);
        Assert.HasCount(1, result.Items);
        Assert.AreEqual(1, result.TotalPages);
    }

    [TestMethod]
    public async Task GetAsync_ForCustomerOrSupporter_ForcesActiveFilter()
    {
        var repository = new RepositoryStub();
        var service = new ViolationBehaviorService(repository);

        await service.GetAsync(
            new ViolationBehaviorQueryDto(IsActive: false),
            includeInactive: false);

        Assert.AreEqual(true, repository.RequestedIsActive);
    }

    [TestMethod]
    public async Task GetByIdAsync_ForCustomerOrSupporter_HidesInactiveDefinition()
    {
        var behavior = Behavior();
        behavior.IsActive = false;
        var service = new ViolationBehaviorService(
            new RepositoryStub { Current = behavior });

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetByIdAsync(behavior.BehaviorId, includeInactive: false));
    }

    [TestMethod]
    public async Task UpdateAsync_UpdatesTrackedDefinition()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var service = new ViolationBehaviorService(repository);

        var result = await service.UpdateAsync(
            behavior.BehaviorId,
            new UpdateViolationBehaviorDto(
                "abusive_comment",
                "Abusive comment",
                "Posts abusive content.",
                "medium",
                false));

        Assert.AreEqual("ABUSIVE_COMMENT", behavior.BehaviorCode);
        Assert.AreEqual("medium", result.Severity);
        Assert.IsFalse(result.IsActive);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenBehaviorHasDependencies_ReturnsConflict()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub
        {
            Current = behavior,
            HasDependencies = true
        };
        var service = new ViolationBehaviorService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.DeleteAsync(behavior.BehaviorId));

        Assert.IsNull(repository.Deleted);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenBehaviorIsEligible_DeletesDefinition()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var service = new ViolationBehaviorService(repository);

        await service.DeleteAsync(behavior.BehaviorId);

        Assert.AreSame(behavior, repository.Deleted);
        Assert.AreEqual(1, repository.SaveCount);
    }

    private static ViolationBehavior Behavior() => new()
    {
        BehaviorId = Guid.NewGuid(),
        BehaviorCode = "FALSE_SOS_REPORT",
        BehaviorName = "False SOS report",
        Description = "Deliberately creates a false emergency request.",
        Severity = "high",
        IsActive = true
    };

    private sealed class RepositoryStub : IViolationBehaviorRepository
    {
        public ViolationBehavior? Current { get; init; }
        public int TotalCount { get; init; }
        public bool CodeExists { get; init; }
        public bool HasDependencies { get; init; }
        public ViolationBehavior? Added { get; private set; }
        public ViolationBehavior? Deleted { get; private set; }
        public int SaveCount { get; private set; }
        public string? RequestedSearch { get; private set; }
        public string? RequestedSeverity { get; private set; }
        public string? RequestedAudience { get; private set; }
        public int RequestedPageNumber { get; private set; }
        public int RequestedPageSize { get; private set; }
        public bool? RequestedIsActive { get; private set; }

        public Task<(IReadOnlyList<ViolationBehavior> Items, int TotalCount)> GetPagedAsync(
            string? search,
            string? severity,
            string? audience,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            RequestedSearch = search;
            RequestedSeverity = severity;
            RequestedAudience = audience;
            RequestedPageNumber = pageNumber;
            RequestedPageSize = pageSize;
            RequestedIsActive = isActive;
            IReadOnlyList<ViolationBehavior> items = Current is null ? [] : [Current];
            return Task.FromResult((items, TotalCount));
        }

        public Task<ViolationBehavior?> GetByIdAsync(
            Guid behaviorId,
            bool asTracking = false,
            CancellationToken cancellationToken = default) => Task.FromResult(Current);

        public Task<bool> CodeExistsAsync(
            string behaviorCode,
            Guid? excludingBehaviorId = null,
            CancellationToken cancellationToken = default) => Task.FromResult(CodeExists);

        public Task<bool> HasDependenciesAsync(
            Guid behaviorId,
            CancellationToken cancellationToken = default) => Task.FromResult(HasDependencies);

        public Task AddAsync(
            ViolationBehavior behavior,
            CancellationToken cancellationToken = default)
        {
            Added = behavior;
            return Task.CompletedTask;
        }

        public void Delete(ViolationBehavior behavior)
        {
            Deleted = behavior;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }
}
