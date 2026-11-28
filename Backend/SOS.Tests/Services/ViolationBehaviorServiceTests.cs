using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.ViolationBehaviors;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ViolationBehaviorServiceTests
{
    [TestMethod]
    [TestCategory("UT050-01")]
    public async Task CreateAsync_NormalizesAndPersistsDefinition()
    {
        var repository = new RepositoryStub();
        var service = new ViolationBehaviorService(repository);

        var result = await service.CreateAsync(new CreateViolationBehaviorDto(
            " customer_false_sos_report ",
            " False SOS report ",
            " Deliberately creates a false emergency request. ",
            " HIGH ",
            TargetActorType: " CUSTOMER "));

        Assert.AreEqual("CUSTOMER_FALSE_SOS_REPORT", result.BehaviorCode);
        Assert.AreEqual("CUSTOMER", result.TargetActorType);
        Assert.AreEqual("False SOS report", result.BehaviorName);
        Assert.AreEqual("high", result.Severity);
        Assert.IsTrue(result.IsActive);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.IsNotNull(repository.Added);
    }

    [TestMethod]
    [TestCategory("UT050-02")]
    public async Task CreateAsync_WhenCodeExists_ReturnsConflict()
    {
        var repository = new RepositoryStub { CodeExists = true };
        var service = new ViolationBehaviorService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.CreateAsync(new CreateViolationBehaviorDto(
                "CUSTOMER_FALSE_SOS_REPORT",
                "False SOS report",
                "Description",
                "high",
                TargetActorType: "CUSTOMER")));
    }

    [TestMethod]
    [TestCategory("UT050-03")]
    public async Task CreateAsync_WhenSeverityIsInvalid_ReturnsValidationFailure()
    {
        var service = new ViolationBehaviorService(new RepositoryStub());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateAsync(new CreateViolationBehaviorDto(
                "CUSTOMER_FALSE_SOS_REPORT",
                "False SOS report",
                "Description",
                "extreme",
                TargetActorType: "CUSTOMER")));
    }

    [TestMethod]
    [TestCategory("UT050-04")]
    public async Task CreateAsync_WithMinimumFieldLengths_PersistsDefinition()
    {
        var repository = new RepositoryStub();

        var result = await new ViolationBehaviorService(repository).CreateAsync(
            new CreateViolationBehaviorDto("GENERAL_A", "OK", "D", "low", TargetActorType: "GENERAL"));

        Assert.AreEqual("GENERAL_A", result.BehaviorCode);
        Assert.AreEqual("OK", result.BehaviorName);
        Assert.AreEqual("D", result.Description);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT050-05")]
    public async Task CreateAsync_WithMaximumFieldLengths_PersistsDefinition()
    {
        var repository = new RepositoryStub();
        var code = "GENERAL_" + new string('B', 92);
        var name = new string('N', 150);
        var description = new string('D', 2000);

        var result = await new ViolationBehaviorService(repository).CreateAsync(
            new CreateViolationBehaviorDto(code, name, description, "critical", TargetActorType: "GENERAL"));

        Assert.AreEqual(code, result.BehaviorCode);
        Assert.AreEqual(name, result.BehaviorName);
        Assert.AreEqual(description, result.Description);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT048-01")]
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
    [TestCategory("UT048-02")]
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
    [TestCategory("UT048-05")]
    public async Task GetAsync_WithGeneralAudience_NormalizesAndForwardsAudience()
    {
        var repository = new RepositoryStub();

        await new ViolationBehaviorService(repository).GetAsync(
            new ViolationBehaviorQueryDto(Audience: " GENERAL "),
            includeInactive: false);

        Assert.AreEqual("general", repository.RequestedAudience);
        Assert.AreEqual(true, repository.RequestedIsActive);
    }

    [TestMethod]
    [TestCategory("UT048-03")]
    public async Task GetAsync_WithInvalidSeverity_RejectsBeforeRepositoryQuery()
    {
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new ViolationBehaviorService(repository).GetAsync(
                new ViolationBehaviorQueryDto(Severity: "extreme"), true));

        Assert.AreEqual(0, repository.GetPagedCallCount);
    }

    [TestMethod]
    [TestCategory("UT048-04")]
    public async Task GetAsync_WithMinimumPageSizeAndNoMatches_ReturnsEmptyFirstPage()
    {
        var repository = new RepositoryStub();

        var result = await new ViolationBehaviorService(repository).GetAsync(
            new ViolationBehaviorQueryDto(PageNumber: 1, PageSize: 1),
            includeInactive: true);

        Assert.AreEqual(1, repository.RequestedPageNumber);
        Assert.AreEqual(1, repository.RequestedPageSize);
        Assert.AreEqual(0, result.TotalItems);
        Assert.AreEqual(0, result.TotalPages);
        Assert.HasCount(0, result.Items);
    }

    [TestMethod]
    [TestCategory("UT049-02")]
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
    [TestCategory("UT049-01")]
    public async Task GetByIdAsync_WithActiveDefinition_ReturnsMappedDefinition()
    {
        var behavior = Behavior();

        var result = await new ViolationBehaviorService(new RepositoryStub { Current = behavior })
            .GetByIdAsync(behavior.BehaviorId, includeInactive: false);

        Assert.AreEqual(behavior.BehaviorId, result.BehaviorId);
        Assert.AreEqual(behavior.BehaviorCode, result.BehaviorCode);
    }

    [TestMethod]
    [TestCategory("UT049-03")]
    public async Task GetByIdAsync_WithEmptyId_RejectsBeforeRepositoryLookup()
    {
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new ViolationBehaviorService(repository).GetByIdAsync(Guid.Empty, true));

        Assert.AreEqual(0, repository.GetByIdCallCount);
    }

    [TestMethod]
    [TestCategory("UT049-04")]
    public async Task GetByIdAsync_WithInactiveDefinitionAndManagementAccess_ReturnsDefinition()
    {
        var behavior = Behavior();
        behavior.IsActive = false;

        var result = await new ViolationBehaviorService(
                new RepositoryStub { Current = behavior })
            .GetByIdAsync(behavior.BehaviorId, includeInactive: true);

        Assert.AreEqual(behavior.BehaviorId, result.BehaviorId);
        Assert.IsFalse(result.IsActive);
    }

    [TestMethod]
    [TestCategory("UT051-01")]
    public async Task UpdateAsync_UpdatesTrackedDefinition()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var service = new ViolationBehaviorService(repository);

        var result = await service.UpdateAsync(
            behavior.BehaviorId,
            new UpdateViolationBehaviorDto(
                "general_abusive_comment",
                "Abusive comment",
                "Posts abusive content.",
                "medium",
                false,
                TargetActorType: "GENERAL"));

        Assert.AreEqual("GENERAL_ABUSIVE_COMMENT", behavior.BehaviorCode);
        Assert.AreEqual("medium", result.Severity);
        Assert.IsFalse(result.IsActive);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT051-02")]
    public async Task UpdateAsync_WhenBehaviorDoesNotExist_ThrowsWithoutSaving()
    {
        var repository = new RepositoryStub();
        var id = Guid.NewGuid();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            new ViolationBehaviorService(repository).UpdateAsync(id,
                new UpdateViolationBehaviorDto("GENERAL_VALID_CODE", "Valid name", "Description", "low", true, "GENERAL")));

        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT051-03")]
    public async Task UpdateAsync_WithNameAtMaximumLength_SavesSuccessfully()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var name = new string('N', 150);

        var result = await new ViolationBehaviorService(repository).UpdateAsync(
            behavior.BehaviorId,
            new UpdateViolationBehaviorDto("GENERAL_VALID_CODE", name, "Description", "critical", true, "GENERAL"));

        Assert.AreEqual(name, result.BehaviorName);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT051-04")]
    public async Task UpdateAsync_WhenAnotherBehaviorOwnsCode_RejectsWithoutMutationOrSave()
    {
        var behavior = Behavior();
        var originalCode = behavior.BehaviorCode;
        var originalName = behavior.BehaviorName;
        var repository = new RepositoryStub { Current = behavior, CodeExists = true };

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            new ViolationBehaviorService(repository).UpdateAsync(
                behavior.BehaviorId,
                new UpdateViolationBehaviorDto(
                    "general_duplicate", "Changed name", "Changed description", "low", false, "GENERAL")));

        Assert.AreEqual(behavior.BehaviorId, repository.LastExcludedBehaviorId);
        Assert.AreEqual("GENERAL_DUPLICATE", repository.LastCheckedCode);
        Assert.AreEqual(originalCode, behavior.BehaviorCode);
        Assert.AreEqual(originalName, behavior.BehaviorName);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT050-06")]
    public async Task CreateAsync_WithSuffixOnly_AddsTargetActorPrefix()
    {
        var repository = new RepositoryStub();

        var result = await new ViolationBehaviorService(repository).CreateAsync(
            new CreateViolationBehaviorDto(
                "false_sos_report",
                "False SOS report",
                "Description",
                "high",
                TargetActorType: "CUSTOMER"));

        Assert.AreEqual("CUSTOMER_FALSE_SOS_REPORT", result.BehaviorCode);
        Assert.AreEqual("CUSTOMER", result.TargetActorType);
    }

    [TestMethod]
    [TestCategory("UT050-07")]
    public async Task CreateAsync_WhenPrefixDoesNotMatchTargetActor_RejectsBeforeSaving()
    {
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new ViolationBehaviorService(repository).CreateAsync(
                new CreateViolationBehaviorDto(
                    "SUPPORTER_ABANDON_MISSION",
                    "Abandon mission",
                    "Description",
                    "high",
                    TargetActorType: "CUSTOMER")));

        Assert.IsNull(repository.Added);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    [TestCategory("UT052-02")]
    public async Task DeleteAsync_WhenBehaviorHasDependencies_DeactivatesDefinition()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub
        {
            Current = behavior,
            HasDependencies = true
        };
        var service = new ViolationBehaviorService(repository);

        var result = await service.DeleteAsync(behavior.BehaviorId);

        Assert.AreEqual("deactivated", result.Action);
        Assert.IsFalse(behavior.IsActive);
        Assert.AreEqual(1, repository.DeleteOrDeactivateCallCount);
    }

    [TestMethod]
    [TestCategory("UT052-01")]
    public async Task DeleteAsync_WhenBehaviorIsEligible_DeletesDefinition()
    {
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var service = new ViolationBehaviorService(repository);

        var result = await service.DeleteAsync(behavior.BehaviorId);

        Assert.AreEqual("deleted", result.Action);
        Assert.AreSame(behavior, repository.Deleted);
        Assert.AreEqual(1, repository.DeleteOrDeactivateCallCount);
    }

    [TestMethod]
    [TestCategory("UT052-03")]
    public async Task DeleteAsync_WhenBehaviorDoesNotExist_ThrowsWithoutSaving()
    {
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            new ViolationBehaviorService(repository).DeleteAsync(Guid.NewGuid()));

        Assert.IsNull(repository.Deleted);
        Assert.AreEqual(1, repository.DeleteOrDeactivateCallCount);
    }

    [TestMethod]
    [TestCategory("UT052-04")]
    public async Task DeleteAsync_WithEmptyId_RejectsBeforeRepositoryAccess()
    {
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new ViolationBehaviorService(repository).DeleteAsync(Guid.Empty));

        Assert.AreEqual(0, repository.DeleteOrDeactivateCallCount);
        Assert.IsNull(repository.Deleted);
        Assert.AreEqual(0, repository.SaveCount);
    }

    private static ViolationBehavior Behavior() => new()
    {
        BehaviorId = Guid.NewGuid(),
        BehaviorCode = "GENERAL_FALSE_SOS_REPORT",
        BehaviorName = "False SOS report",
        Description = "Deliberately creates a false emergency request.",
        Severity = "high",
        IsActive = true,
        TargetActorType = "GENERAL",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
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
        public int GetPagedCallCount { get; private set; }
        public int GetByIdCallCount { get; private set; }
        public int DeleteOrDeactivateCallCount { get; private set; }
        public Guid? LastExcludedBehaviorId { get; private set; }
        public string? LastCheckedCode { get; private set; }

        public Task<(IReadOnlyList<ViolationBehavior> Items, int TotalCount)> GetPagedAsync(
            string? search,
            string? severity,
            string? audience,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            GetPagedCallCount++;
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
            CancellationToken cancellationToken = default)
        {
            GetByIdCallCount++;
            return Task.FromResult(Current);
        }

        public Task<bool> CodeExistsAsync(
            string behaviorCode,
            Guid? excludingBehaviorId = null,
            CancellationToken cancellationToken = default)
        {
            LastCheckedCode = behaviorCode;
            LastExcludedBehaviorId = excludingBehaviorId;
            return Task.FromResult(CodeExists);
        }

        public Task<ViolationBehaviorDeleteOutcome> DeleteOrDeactivateAsync(
            Guid behaviorId,
            DateTime changedAt,
            CancellationToken cancellationToken = default)
        {
            DeleteOrDeactivateCallCount++;
            if (Current is null)
            {
                return Task.FromResult(ViolationBehaviorDeleteOutcome.NotFound);
            }

            if (HasDependencies)
            {
                Current.IsActive = false;
                Current.UpdatedAt = changedAt;
                return Task.FromResult(ViolationBehaviorDeleteOutcome.Deactivated);
            }

            Deleted = Current;
            return Task.FromResult(ViolationBehaviorDeleteOutcome.Deleted);
        }

        public Task AddAsync(
            ViolationBehavior behavior,
            CancellationToken cancellationToken = default)
        {
            Added = behavior;
            return Task.CompletedTask;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }
}
