using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Penalties;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class PenaltyServiceTests
{
    [TestMethod]
    public async Task CreateAsync_NormalizesAndPersistsPenalty()
    {
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);
        var behaviorId = repository.Behavior.BehaviorId;
        var staffId = Guid.NewGuid();

        var result = await service.CreateAsync(
            new CreatePenaltyDto(behaviorId, " Warning penalty ", 20, 60),
            staffId);

        Assert.AreEqual("Warning penalty", result.PenaltyName);
        Assert.AreEqual(staffId, result.CreatedByStaffId);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.IsNotNull(repository.Added);
    }

    [TestMethod]
    public async Task CreateAsync_WhenBehaviorDoesNotExist_ReturnsValidationFailure()
    {
        var repository = new RepositoryStub { BehaviorExists = false };
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(
            new CreatePenaltyDto(Guid.NewGuid(), "Warning penalty", 10, 60),
            Guid.NewGuid()));
    }

    [TestMethod]
    public async Task CreateAsync_WhenDeductionExceedsCredibilityMaximum_IsRejected()
    {
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(
            new CreatePenaltyDto(repository.Behavior.BehaviorId, "Invalid penalty", 101, 0),
            Guid.NewGuid()));
    }

    [TestMethod]
    public async Task CreateAsync_WhenConsequenceDoesNotMatchSeverity_IsRejected()
    {
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(
            new CreatePenaltyDto(repository.Behavior.BehaviorId, "Too light for high severity", 10, 0),
            Guid.NewGuid()));
    }

    [TestMethod]
    public async Task CreateAsync_ActiveVersion_UsesExclusiveActivationWorkflow()
    {
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        var result = await service.CreateAsync(
            new CreatePenaltyDto(repository.Behavior.BehaviorId, "Duplicate active penalty", 20, 0),
            Guid.NewGuid());

        Assert.IsTrue(result.IsActive);
        Assert.AreSame(repository.Added, repository.ExclusivelySaved);
    }

    [TestMethod]
    public async Task CreateAsync_ForCriticalPermanentSuspension_PersistsPermanentFlag()
    {
        var repository = new RepositoryStub();
        repository.Behavior.Severity = "critical";
        var service = new PenaltyService(repository);

        var result = await service.CreateAsync(
            new CreatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Permanent identity fraud suspension",
                100,
                0,
                IsPermanentSuspension: true),
            Guid.NewGuid());

        Assert.IsTrue(result.IsPermanentSuspension);
        Assert.AreEqual(0, result.SuspensionMinutes);
    }

    [TestMethod]
    public async Task GetAsync_ForCustomerOrSupporter_ForcesActiveFilter()
    {
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        await service.GetAsync(
            new PenaltyQueryDto(Audience: " SUPPORTER ", IsActive: false),
            includeInactive: false);

        Assert.AreEqual(true, repository.RequestedIsActive);
        Assert.AreEqual("supporter", repository.RequestedAudience);
    }

    [TestMethod]
    public async Task GetAsync_WithGeneralAudience_NormalizesAndForwardsAudience()
    {
        var repository = new RepositoryStub();

        await new PenaltyService(repository).GetAsync(
            new PenaltyQueryDto(Audience: " GENERAL "),
            includeInactive: false);

        Assert.AreEqual("general", repository.RequestedAudience);
        Assert.AreEqual(true, repository.RequestedIsActive);
    }

    [TestMethod]
    public async Task GetByIdAsync_ForCustomerOrSupporter_HidesInactivePenalty()
    {
        var penalty = Penalty();
        penalty.IsActive = false;
        var service = new PenaltyService(new RepositoryStub { Current = penalty });

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetByIdAsync(penalty.PenaltyId, includeInactive: false));
    }

    [TestMethod]
    public async Task UpdateAsync_UpdatesConfiguredConsequence()
    {
        var penalty = Penalty();
        var repository = new RepositoryStub { Current = penalty };
        var service = new PenaltyService(repository);

        var result = await service.UpdateAsync(
            penalty.PenaltyId,
            new UpdatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Temporary suspension",
                25,
                1440,
                false),
            Guid.NewGuid());

        Assert.AreEqual(25, result.CredibilityDeduction);
        Assert.AreEqual(1440, result.SuspensionMinutes);
        Assert.IsFalse(result.IsActive);
        Assert.AreEqual(1, repository.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenPenaltyHasHistory_CreatesNewVersionAndPreservesOldValues()
    {
        var penalty = Penalty();
        var originalName = penalty.PenaltyName;
        var originalDeduction = penalty.CredibilityDeduction;
        var repository = new RepositoryStub
        {
            Current = penalty,
            HasViolationRecords = true
        };
        var updaterId = Guid.NewGuid();

        var result = await new PenaltyService(repository).UpdateAsync(
            penalty.PenaltyId,
            new UpdatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Revised penalty",
                25,
                1440,
                true),
            updaterId);

        Assert.AreNotEqual(penalty.PenaltyId, result.PenaltyId);
        Assert.AreEqual(originalName, penalty.PenaltyName);
        Assert.AreEqual(originalDeduction, penalty.CredibilityDeduction);
        Assert.IsFalse(penalty.IsActive);
        Assert.AreEqual("Revised penalty", result.PenaltyName);
        Assert.AreEqual(25, result.CredibilityDeduction);
        Assert.IsTrue(result.IsActive);
        Assert.AreEqual(updaterId, result.CreatedByStaffId);
        Assert.AreSame(repository.Added, repository.ExclusivelySaved);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenPenaltyHasViolationRecords_ReturnsConflict()
    {
        var penalty = Penalty();
        var repository = new RepositoryStub
        {
            Current = penalty,
            HasViolationRecords = true
        };
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.DeleteAsync(penalty.PenaltyId));

        Assert.IsNull(repository.Deleted);
        Assert.AreEqual(0, repository.SaveCount);
    }

    [TestMethod]
    public async Task DeleteAsync_WhenPenaltyIsEligible_DeletesPenalty()
    {
        var penalty = Penalty();
        var repository = new RepositoryStub { Current = penalty };
        var service = new PenaltyService(repository);

        await service.DeleteAsync(penalty.PenaltyId);

        Assert.AreSame(penalty, repository.Deleted);
        Assert.AreEqual(1, repository.SaveCount);
    }

    private static Penalty Penalty() => new()
    {
        PenaltyId = Guid.NewGuid(),
        BehaviorId = Guid.NewGuid(),
        Behavior = new ViolationBehavior
        {
            BehaviorId = Guid.NewGuid(),
            BehaviorCode = "FALSE_SOS",
            BehaviorName = "False SOS",
            Description = "Creates a false SOS request.",
            Severity = "high",
            IsActive = true
        },
        PenaltyName = "False SOS penalty",
        CredibilityDeduction = 50,
        SuspensionMinutes = 10080,
        IsActive = true,
        CreatedByStaffId = Guid.NewGuid(),
        UpdatedAt = DateTime.UtcNow
    };

    private sealed class RepositoryStub : IPenaltyRepository
    {
        public ViolationBehavior Behavior { get; } = new()
        {
            BehaviorId = Guid.NewGuid(),
            BehaviorCode = "FALSE_SOS",
            BehaviorName = "False SOS",
            Description = "Creates a false SOS request.",
            Severity = "high",
            IsActive = true
        };

        public Penalty? Current { get; init; }
        public bool BehaviorExists { get; init; } = true;
        public bool HasViolationRecords { get; init; }
        public Penalty? Added { get; private set; }
        public Penalty? Deleted { get; private set; }
        public Penalty? ExclusivelySaved { get; private set; }
        public int SaveCount { get; private set; }
        public bool? RequestedIsActive { get; private set; }
        public string? RequestedAudience { get; private set; }

        public Task<(IReadOnlyList<Penalty> Items, int TotalCount)> GetPagedAsync(
            string? search,
            Guid? behaviorId,
            string? audience,
            bool? isActive,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            RequestedIsActive = isActive;
            RequestedAudience = audience;
            IReadOnlyList<Penalty> items = Current is null ? [] : [Current];
            return Task.FromResult((items, items.Count));
        }

        public Task<Penalty?> GetByIdAsync(
            Guid penaltyId,
            bool asTracking = false,
            CancellationToken cancellationToken = default)
        {
            var penalty = Added?.PenaltyId == penaltyId
                ? Added
                : Current?.PenaltyId == penaltyId
                    ? Current
                    : null;
            if (penalty is not null)
            {
                penalty.Behavior = Behavior;
                penalty.BehaviorId = Behavior.BehaviorId;
            }
            return Task.FromResult(penalty);
        }

        public Task<bool> BehaviorExistsAsync(
            Guid behaviorId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(BehaviorExists);

        public Task<ViolationBehavior?> GetBehaviorAsync(
            Guid behaviorId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(BehaviorExists ? Behavior : null);

        public Task<bool> HasViolationRecordsAsync(
            Guid penaltyId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(HasViolationRecords);

        public Task AddAsync(Penalty penalty, CancellationToken cancellationToken = default)
        {
            penalty.Behavior = Behavior;
            Added = penalty;
            return Task.CompletedTask;
        }

        public Task<int> SaveWithExclusiveActivationAsync(
            Penalty penalty,
            CancellationToken cancellationToken = default)
        {
            ExclusivelySaved = penalty;
            SaveCount++;
            return Task.FromResult(1);
        }

        public void Delete(Penalty penalty) => Deleted = penalty;

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }
}
