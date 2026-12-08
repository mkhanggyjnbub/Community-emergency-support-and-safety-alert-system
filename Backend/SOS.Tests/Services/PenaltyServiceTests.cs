using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.DTOs.Penalties;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class PenaltyServiceTests
{
    // Mục đích: kiểm tra CreatePenalty với điều kiện tên có khoảng trắng và hành vi vi phạm hợp lệ.
    [TestMethod]
    [TestCategory("UT285-01")]
    public async Task UT285_01_CreateAsync_TrimmedName_PersistsDefinition()
    {
        // Arrange: tên có khoảng trắng và hành vi vi phạm hợp lệ.
        // Act: tạo penalty.
        // Assert: tên được trim, actor được lưu và repository lưu một lần.
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);
        var behaviorId = repository.Behavior.BehaviorId;
        var staffId = Guid.NewGuid();

        var result = await service.CreateAsync(
            new CreatePenaltyDto(behaviorId, " Warning penalty ", 20, 60),
            staffId);

        Assert.AreEqual("Warning penalty", result.PenaltyName);
        Assert.AreEqual(0, result.SupportPointDeduction);
        Assert.AreEqual(staffId, result.CreatedByStaffId);
        Assert.AreEqual(1, repository.SaveCount);
        Assert.IsNotNull(repository.Added);
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện hành vi thuộc Supporter và trừ 15 Support Points.
    [TestMethod]
    [TestCategory("UT285-02")]
    public async Task UT285_02_CreateAsync_SupporterConsequence_PersistsSupportPointDeduction()
    {
        // Arrange: hành vi thuộc Supporter và trừ 15 Support Points.
        // Act: tạo penalty.
        // Assert: mức trừ được lưu đúng.
        var repository = new RepositoryStub();
        repository.Behavior.TargetActorType = "SUPPORTER";
        var result = await new PenaltyService(repository).CreateAsync(
            new CreatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Supporter conduct penalty",
                20,
                60,
                SupportPointDeduction: 15),
            Guid.NewGuid());

        Assert.AreEqual(15, result.SupportPointDeduction);
        Assert.AreEqual(15, repository.Added?.SupportPointDeduction);
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện Supporter chỉ bị trừ Support Points.
    [TestMethod]
    [TestCategory("UT285-03")]
    public async Task UT285_03_CreateAsync_SupportPointOnly_AllowsSupporterConsequence()
    {
        // Arrange: Supporter chỉ bị trừ Support Points.
        // Act: tạo penalty.
        // Assert: không trừ credibility và ghi đúng Support Points.
        var repository = new RepositoryStub();
        repository.Behavior.TargetActorType = "SUPPORTER";
        var result = await new PenaltyService(repository).CreateAsync(
            new CreatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Support Point only penalty",
                0,
                0,
                SupportPointDeduction: 10),
            Guid.NewGuid());

        Assert.AreEqual(0, result.CredibilityDeduction);
        Assert.AreEqual(10, result.SupportPointDeduction);
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện hành vi Customer nhưng penalty trừ Support Points.
    [TestMethod]
    [TestCategory("UT285-04")]
    public async Task UT285_04_CreateAsync_CustomerSupportPointDeduction_RejectsInput()
    {
        // Arrange: hành vi Customer nhưng penalty trừ Support Points.
        // Act: tạo penalty.
        // Assert: báo lỗi dữ liệu.
        var repository = new RepositoryStub();
        repository.Behavior.TargetActorType = "CUSTOMER";

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new PenaltyService(repository).CreateAsync(
                new CreatePenaltyDto(
                    repository.Behavior.BehaviorId,
                    "Invalid customer penalty",
                    20,
                    0,
                    SupportPointDeduction: 10),
                Guid.NewGuid()));
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện behavior được tham chiếu không tồn tại.
    [TestMethod]
    [TestCategory("UT285-05")]
    public async Task UT285_05_CreateAsync_MissingBehavior_RejectsInput()
    {
        // Arrange: behavior được tham chiếu không tồn tại.
        // Act: tạo penalty.
        // Assert: báo lỗi validation.
        var repository = new RepositoryStub { BehaviorExists = false };
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(
            new CreatePenaltyDto(Guid.NewGuid(), "Warning penalty", 10, 60),
            Guid.NewGuid()));
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện mức trừ credibility là 41.
    [TestMethod]
    [TestCategory("UT285-06")]
    public async Task UT285_06_CreateAsync_DeductionAboveForty_RejectsInput()
    {
        // Arrange: mức trừ credibility là 41.
        // Act: tạo penalty.
        // Assert: báo lỗi ranh giới.
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(
            new CreatePenaltyDto(repository.Behavior.BehaviorId, "Invalid penalty", 41, 0),
            Guid.NewGuid()));
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện hành vi high nhưng hậu quả quá nhẹ.
    [TestMethod]
    [TestCategory("UT285-07")]
    public async Task UT285_07_CreateAsync_ConsequenceBelowSeverity_RejectsInput()
    {
        // Arrange: hành vi high nhưng hậu quả quá nhẹ.
        // Act: tạo penalty.
        // Assert: báo lỗi quy tắc severity.
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(
            new CreatePenaltyDto(repository.Behavior.BehaviorId, "Too light for high severity", 10, 0),
            Guid.NewGuid()));
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện phiên bản penalty mới ở trạng thái active.
    [TestMethod]
    [TestCategory("UT285-08")]
    public async Task UT285_08_CreateAsync_ActiveVersion_UsesExclusiveActivation()
    {
        // Arrange: phiên bản penalty mới ở trạng thái active.
        // Act: tạo penalty.
        // Assert: lưu bằng quy trình kích hoạt độc quyền.
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        var result = await service.CreateAsync(
            new CreatePenaltyDto(repository.Behavior.BehaviorId, "Duplicate active penalty", 20, 0),
            Guid.NewGuid());

        Assert.IsTrue(result.IsActive);
        Assert.AreSame(repository.Added, repository.ExclusivelySaved);
    }

    // Mục đích: kiểm tra CreatePenalty với điều kiện hành vi critical và đình chỉ vĩnh viễn.
    [TestMethod]
    [TestCategory("UT285-09")]
    public async Task UT285_09_CreateAsync_CriticalPermanentSuspension_PersistsFlag()
    {
        // Arrange: hành vi critical và đình chỉ vĩnh viễn.
        // Act: tạo penalty.
        // Assert: cờ vĩnh viễn được lưu, thời hạn bằng không.
        var repository = new RepositoryStub();
        repository.Behavior.Severity = "critical";
        var service = new PenaltyService(repository);

        var result = await service.CreateAsync(
            new CreatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Permanent identity fraud suspension",
                40,
                0,
                IsPermanentSuspension: true),
            Guid.NewGuid());

        Assert.IsTrue(result.IsPermanentSuspension);
        Assert.AreEqual(0, result.SuspensionMinutes);
    }

    // Mục đích: kiểm tra ViewPenalties với điều kiện Customer/Supporter yêu cầu penalty inactive.
    [TestMethod]
    [TestCategory("UT287-01")]
    public async Task UT287_01_GetAsync_PublicActor_ForcesActiveOnly()
    {
        // Arrange: Customer/Supporter yêu cầu penalty inactive.
        // Act: xem danh sách penalty.
        // Assert: repository chỉ truy vấn active và audience được chuẩn hóa.
        var repository = new RepositoryStub();
        var service = new PenaltyService(repository);

        await service.GetAsync(
            new PenaltyQueryDto(Audience: " SUPPORTER ", IsActive: false),
            includeInactive: false);

        Assert.AreEqual(true, repository.RequestedIsActive);
        Assert.AreEqual("supporter", repository.RequestedAudience);
    }

    // Mục đích: kiểm tra ViewPenalties với điều kiện audience GENERAL có khoảng trắng.
    [TestMethod]
    [TestCategory("UT287-02")]
    public async Task UT287_02_GetAsync_GeneralAudience_NormalizesFilter()
    {
        // Arrange: audience GENERAL có khoảng trắng.
        // Act: xem danh sách penalty.
        // Assert: audience thành general và chỉ truy vấn active.
        var repository = new RepositoryStub();

        await new PenaltyService(repository).GetAsync(
            new PenaltyQueryDto(Audience: " GENERAL "),
            includeInactive: false);

        Assert.AreEqual("general", repository.RequestedAudience);
        Assert.AreEqual(true, repository.RequestedIsActive);
    }

    // Mục đích: kiểm tra ViewPenalty với điều kiện penalty inactive và actor không có quyền quản lý.
    [TestMethod]
    [TestCategory("UT288-01")]
    public async Task UT288_01_GetByIdAsync_InactiveForPublicActor_RejectsAccess()
    {
        // Arrange: penalty inactive và actor không có quyền quản lý.
        // Act: xem chi tiết penalty.
        // Assert: báo không tìm thấy.
        var penalty = Penalty();
        penalty.IsActive = false;
        var service = new PenaltyService(new RepositoryStub { Current = penalty });

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetByIdAsync(penalty.PenaltyId, includeInactive: false));
    }

    // Mục đích: kiểm tra UpdatePenalty với điều kiện penalty tồn tại và hậu quả mới hợp lệ.
    [TestMethod]
    [TestCategory("UT289-01")]
    public async Task UT289_01_UpdateAsync_ValidConsequence_PersistsChanges()
    {
        // Arrange: penalty tồn tại và hậu quả mới hợp lệ.
        // Act: cập nhật penalty.
        // Assert: mức trừ, thời hạn và active được cập nhật.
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

    // Mục đích: kiểm tra UpdatePenalty với điều kiện penalty có lịch sử vi phạm.
    [TestMethod]
    [TestCategory("UT289-02")]
    public async Task UT289_02_UpdateAsync_ReferencedHistory_CreatesNewVersion()
    {
        // Arrange: penalty có lịch sử vi phạm.
        // Act: cập nhật penalty.
        // Assert: tạo phiên bản mới, giữ giá trị cũ và actor cập nhật.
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

    // Mục đích: kiểm tra UpdatePenalty với điều kiện penalty có lịch sử và bản thay thế inactive.
    [TestMethod]
    [TestCategory("UT289-03")]
    public async Task UT289_03_UpdateAsync_InactiveReplacement_KeepsOldVersionActive()
    {
        // Arrange: penalty có lịch sử và bản thay thế inactive.
        // Act: cập nhật penalty.
        // Assert: bản cũ vẫn active, bản mới inactive.
        var penalty = Penalty();
        var repository = new RepositoryStub
        {
            Current = penalty,
            HasViolationRecords = true
        };

        var result = await new PenaltyService(repository).UpdateAsync(
            penalty.PenaltyId,
            new UpdatePenaltyDto(
                repository.Behavior.BehaviorId,
                "Draft replacement penalty",
                25,
                1440,
                false),
            Guid.NewGuid());

        Assert.IsTrue(penalty.IsActive);
        Assert.IsFalse(result.IsActive);
        Assert.AreNotEqual(penalty.PenaltyId, result.PenaltyId);
    }

    // Mục đích: kiểm tra DeletePenalty với điều kiện penalty được tham chiếu bởi lịch sử vi phạm.
    [TestMethod]
    [TestCategory("UT286-01")]
    public async Task UT286_01_DeleteAsync_ReferencedHistory_DeactivatesInstead()
    {
        // Arrange: penalty được tham chiếu bởi lịch sử vi phạm.
        // Act: xóa penalty.
        // Assert: chỉ deactive và giữ bản ghi.
        var penalty = Penalty();
        var repository = new RepositoryStub
        {
            Current = penalty,
            HasViolationRecords = true
        };
        var service = new PenaltyService(repository);

        var result = await service.DeleteAsync(penalty.PenaltyId);

        Assert.IsFalse(penalty.IsActive);
        Assert.AreEqual("deactivated", result.Action);
        Assert.IsFalse(repository.WasHardDeleted);
        Assert.AreEqual(1, repository.SaveCount);
    }

    // Mục đích: kiểm tra DeletePenalty với điều kiện penalty không có lịch sử phụ thuộc.
    [TestMethod]
    [TestCategory("UT286-02")]
    public async Task UT286_02_DeleteAsync_UnreferencedDefinition_RemovesRecord()
    {
        // Arrange: penalty không có lịch sử phụ thuộc.
        // Act: xóa penalty.
        // Assert: xóa vật lý một lần.
        var penalty = Penalty();
        var repository = new RepositoryStub { Current = penalty };
        var service = new PenaltyService(repository);

        var result = await service.DeleteAsync(penalty.PenaltyId);

        Assert.AreEqual("deleted", result.Action);
        Assert.IsTrue(repository.WasHardDeleted);
        Assert.AreEqual(1, repository.SaveCount);
    }

    // Mục đích: kiểm tra DeletePenalty với điều kiện ID penalty không tồn tại.
    [TestMethod]
    [TestCategory("UT286-03")]
    public async Task UT286_03_DeleteAsync_MissingDefinition_RejectsRequest()
    {
        // Arrange: ID penalty không tồn tại.
        // Act: xóa penalty.
        // Assert: báo không tìm thấy.
        var service = new PenaltyService(new RepositoryStub());

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.DeleteAsync(Guid.NewGuid()));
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
            IsActive = true,
            TargetActorType = "GENERAL"
        },
        PenaltyName = "False SOS penalty",
        CredibilityDeduction = 25,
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
            IsActive = true,
            TargetActorType = "GENERAL"
        };

        public Penalty? Current { get; init; }
        public bool BehaviorExists { get; init; } = true;
        public bool HasViolationRecords { get; init; }
        public Penalty? Added { get; private set; }
        public Penalty? ExclusivelySaved { get; private set; }
        public bool WasHardDeleted { get; private set; }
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
            if (penalty.IsActive && Current is not null &&
                Current.PenaltyId != penalty.PenaltyId &&
                Current.BehaviorId == penalty.BehaviorId)
            {
                Current.IsActive = false;
            }
            ExclusivelySaved = penalty;
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<PenaltyDeleteOutcome> DeleteOrDeactivateAsync(
            Guid penaltyId,
            DateTime changedAt,
            CancellationToken cancellationToken = default)
        {
            if (Current is null || Current.PenaltyId != penaltyId)
            {
                return Task.FromResult(PenaltyDeleteOutcome.NotFound);
            }

            SaveCount++;
            if (HasViolationRecords)
            {
                Current.IsActive = false;
                Current.UpdatedAt = changedAt;
                return Task.FromResult(PenaltyDeleteOutcome.Deactivated);
            }

            WasHardDeleted = true;
            return Task.FromResult(PenaltyDeleteOutcome.Deleted);
        }
    }
}
