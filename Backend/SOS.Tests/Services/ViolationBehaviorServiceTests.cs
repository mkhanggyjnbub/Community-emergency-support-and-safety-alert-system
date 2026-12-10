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
    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản mã, tên, mô tả và severity có khoảng trắng/chữ hoa.
    [TestMethod]
    [TestCategory("UT050-01")]
    public async Task UT050_01_CreateAsync_NormalizedFields_PersistsDefinition()
    {
        // Arrange: mã, tên, mô tả và severity có khoảng trắng/chữ hoa.
        // Act: tạo định nghĩa vi phạm.
        // Assert: các trường được chuẩn hóa và lưu một lần.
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

    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản repository báo mã đã tồn tại.
    [TestMethod]
    [TestCategory("UT050-02")]
    public async Task UT050_02_CreateAsync_DuplicateCode_RejectsConflict()
    {
        // Arrange: repository báo mã đã tồn tại.
        // Act: tạo định nghĩa trùng mã.
        // Assert: dịch vụ báo xung đột.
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

    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản severity cực trị không được hỗ trợ.
    [TestMethod]
    [TestCategory("UT050-03")]
    public async Task UT050_03_CreateAsync_InvalidSeverity_RejectsValidation()
    {
        // Arrange: severity cực trị không được hỗ trợ.
        // Act: tạo định nghĩa vi phạm.
        // Assert: dịch vụ từ chối dữ liệu.
        var service = new ViolationBehaviorService(new RepositoryStub());

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            service.CreateAsync(new CreateViolationBehaviorDto(
                "CUSTOMER_FALSE_SOS_REPORT",
                "False SOS report",
                "Description",
                "extreme",
                TargetActorType: "CUSTOMER")));
    }

    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản mã, tên và mô tả ở độ dài tối thiểu.
    [TestMethod]
    [TestCategory("UT050-04")]
    public async Task UT050_04_CreateAsync_MinimumFieldLengths_PersistsDefinition()
    {
        // Arrange: mã, tên và mô tả ở độ dài tối thiểu.
        // Act: tạo định nghĩa vi phạm.
        // Assert: giá trị biên hợp lệ được lưu.
        var repository = new RepositoryStub();

        var result = await new ViolationBehaviorService(repository).CreateAsync(
            new CreateViolationBehaviorDto("GENERAL_A", "OK", "D", "low", TargetActorType: "GENERAL"));

        Assert.AreEqual("GENERAL_A", result.BehaviorCode);
        Assert.AreEqual("OK", result.BehaviorName);
        Assert.AreEqual("D", result.Description);
        Assert.AreEqual(1, repository.SaveCount);
    }

    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản mã, tên và mô tả ở độ dài tối đa.
    [TestMethod]
    [TestCategory("UT050-05")]
    public async Task UT050_05_CreateAsync_MaximumFieldLengths_PersistsDefinition()
    {
        // Arrange: mã, tên và mô tả ở độ dài tối đa.
        // Act: tạo định nghĩa vi phạm.
        // Assert: giá trị biên hợp lệ được lưu nguyên vẹn.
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

    // Mục đích: kiểm tra ViewViolationBehaviors theo kịch bản trang số 0, page size 500 và bộ lọc có khoảng trắng.
    [TestMethod]
    [TestCategory("UT048-01")]
    public async Task UT048_01_GetAsync_OversizedPage_NormalizesFiltersAndItems()
    {
        // Arrange: trang số 0, page size 500 và bộ lọc có khoảng trắng.
        // Act: lấy danh sách định nghĩa.
        // Assert: trang chuẩn hóa thành 1, size 100 và dữ liệu được ánh xạ.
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

    // Mục đích: kiểm tra ViewViolationBehaviors theo kịch bản khách hàng hoặc supporter yêu cầu cả bản ghi inactive.
    [TestMethod]
    [TestCategory("UT048-02")]
    public async Task UT048_02_GetAsync_PublicActor_ForcesActiveOnly()
    {
        // Arrange: khách hàng hoặc supporter yêu cầu cả bản ghi inactive.
        // Act: lấy danh sách định nghĩa.
        // Assert: repository chỉ nhận bộ lọc active.
        var repository = new RepositoryStub();
        var service = new ViolationBehaviorService(repository);

        await service.GetAsync(
            new ViolationBehaviorQueryDto(IsActive: false),
            includeInactive: false);

        Assert.AreEqual(true, repository.RequestedIsActive);
    }

    // Mục đích: kiểm tra ViewViolationBehaviors theo kịch bản audience GENERAL có khoảng trắng.
    [TestMethod]
    [TestCategory("UT048-05")]
    public async Task UT048_05_GetAsync_GeneralAudience_NormalizesFilter()
    {
        // Arrange: audience GENERAL có khoảng trắng.
        // Act: lấy danh sách định nghĩa.
        // Assert: audience thành general và chỉ thấy active.
        var repository = new RepositoryStub();

        await new ViolationBehaviorService(repository).GetAsync(
            new ViolationBehaviorQueryDto(Audience: " GENERAL "),
            includeInactive: false);

        Assert.AreEqual("general", repository.RequestedAudience);
        Assert.AreEqual(true, repository.RequestedIsActive);
    }

    // Mục đích: kiểm tra ViewViolationBehaviors theo kịch bản severity không nằm trong danh mục.
    [TestMethod]
    [TestCategory("UT048-03")]
    public async Task UT048_03_GetAsync_InvalidSeverity_RejectsBeforeQuery()
    {
        // Arrange: severity không nằm trong danh mục.
        // Act: lấy danh sách định nghĩa.
        // Assert: báo lỗi trước khi truy vấn repository.
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new ViolationBehaviorService(repository).GetAsync(
                new ViolationBehaviorQueryDto(Severity: "extreme"), true));

        Assert.AreEqual(0, repository.GetPagedCallCount);
    }

    // Mục đích: kiểm tra ViewViolationBehaviors theo kịch bản page size tối thiểu và không có bản ghi.
    [TestMethod]
    [TestCategory("UT048-04")]
    public async Task UT048_04_GetAsync_MinimumPageSize_ReturnsEmptyFirstPage()
    {
        // Arrange: page size tối thiểu và không có bản ghi.
        // Act: lấy danh sách định nghĩa.
        // Assert: trang đầu rỗng, tổng số trang bằng không.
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

    // Mục đích: kiểm tra ViewViolationBehavior theo kịch bản bản ghi inactive và actor không có quyền quản lý.
    [TestMethod]
    [TestCategory("UT049-02")]
    public async Task UT049_02_GetByIdAsync_InactiveForPublicActor_RejectsAccess()
    {
        // Arrange: bản ghi inactive và actor không có quyền quản lý.
        // Act: xem chi tiết định nghĩa.
        // Assert: báo không tìm thấy.
        var behavior = Behavior();
        behavior.IsActive = false;
        var service = new ViolationBehaviorService(
            new RepositoryStub { Current = behavior });

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.GetByIdAsync(behavior.BehaviorId, includeInactive: false));
    }

    // Mục đích: kiểm tra ViewViolationBehavior theo kịch bản bản ghi active đã tồn tại.
    [TestMethod]
    [TestCategory("UT049-01")]
    public async Task UT049_01_GetByIdAsync_ActiveDefinition_ReturnsMappedDetails()
    {
        // Arrange: bản ghi active đã tồn tại.
        // Act: xem chi tiết định nghĩa.
        // Assert: ID và mã trả về khớp repository.
        var behavior = Behavior();

        var result = await new ViolationBehaviorService(new RepositoryStub { Current = behavior })
            .GetByIdAsync(behavior.BehaviorId, includeInactive: false);

        Assert.AreEqual(behavior.BehaviorId, result.BehaviorId);
        Assert.AreEqual(behavior.BehaviorCode, result.BehaviorCode);
    }

    // Mục đích: kiểm tra ViewViolationBehavior theo kịch bản ID rỗng.
    [TestMethod]
    [TestCategory("UT049-03")]
    public async Task UT049_03_GetByIdAsync_EmptyId_RejectsBeforeLookup()
    {
        // Arrange: ID rỗng.
        // Act: xem chi tiết định nghĩa.
        // Assert: báo lỗi trước khi truy vấn.
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            new ViolationBehaviorService(repository).GetByIdAsync(Guid.Empty, true));

        Assert.AreEqual(0, repository.GetByIdCallCount);
    }

    // Mục đích: kiểm tra ViewViolationBehavior theo kịch bản bản ghi inactive và quyền quản lý.
    [TestMethod]
    [TestCategory("UT049-04")]
    public async Task UT049_04_GetByIdAsync_InactiveForManager_ReturnsDefinition()
    {
        // Arrange: bản ghi inactive và quyền quản lý.
        // Act: xem chi tiết định nghĩa.
        // Assert: trả bản ghi inactive.
        var behavior = Behavior();
        behavior.IsActive = false;

        var result = await new ViolationBehaviorService(
                new RepositoryStub { Current = behavior })
            .GetByIdAsync(behavior.BehaviorId, includeInactive: true);

        Assert.AreEqual(behavior.BehaviorId, result.BehaviorId);
        Assert.IsFalse(result.IsActive);
    }

    // Mục đích: kiểm tra UpdateViolationBehavior theo kịch bản bản ghi tồn tại và dữ liệu cập nhật hợp lệ.
    [TestMethod]
    [TestCategory("UT051-01")]
    public async Task UT051_01_UpdateAsync_ValidFields_PersistsTrackedDefinition()
    {
        // Arrange: bản ghi tồn tại và dữ liệu cập nhật hợp lệ.
        // Act: cập nhật định nghĩa.
        // Assert: mã, severity và active thay đổi, lưu một lần.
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

    // Mục đích: kiểm tra UpdateViolationBehavior theo kịch bản ID định nghĩa không tồn tại.
    [TestMethod]
    [TestCategory("UT051-02")]
    public async Task UT051_02_UpdateAsync_MissingDefinition_RejectsWithoutSave()
    {
        // Arrange: ID định nghĩa không tồn tại.
        // Act: cập nhật định nghĩa.
        // Assert: báo không tìm thấy và không lưu.
        var repository = new RepositoryStub();
        var id = Guid.NewGuid();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            new ViolationBehaviorService(repository).UpdateAsync(id,
                new UpdateViolationBehaviorDto("GENERAL_VALID_CODE", "Valid name", "Description", "low", true, "GENERAL")));

        Assert.AreEqual(0, repository.SaveCount);
    }

    // Mục đích: kiểm tra UpdateViolationBehavior theo kịch bản tên dài đúng 150 ký tự.
    [TestMethod]
    [TestCategory("UT051-03")]
    public async Task UT051_03_UpdateAsync_MaximumNameLength_PersistsDefinition()
    {
        // Arrange: tên dài đúng 150 ký tự.
        // Act: cập nhật định nghĩa.
        // Assert: tên được giữ nguyên và lưu một lần.
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var name = new string('N', 150);

        var result = await new ViolationBehaviorService(repository).UpdateAsync(
            behavior.BehaviorId,
            new UpdateViolationBehaviorDto("GENERAL_VALID_CODE", name, "Description", "critical", true, "GENERAL"));

        Assert.AreEqual(name, result.BehaviorName);
        Assert.AreEqual(1, repository.SaveCount);
    }

    // Mục đích: kiểm tra UpdateViolationBehavior theo kịch bản mã thuộc bản ghi khác.
    [TestMethod]
    [TestCategory("UT051-04")]
    public async Task UT051_04_UpdateAsync_DuplicateCode_RejectsWithoutMutation()
    {
        // Arrange: mã thuộc bản ghi khác.
        // Act: cập nhật định nghĩa.
        // Assert: báo xung đột, không đổi bản ghi và không lưu.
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

    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản mã chỉ có hậu tố và actor là CUSTOMER.
    [TestMethod]
    [TestCategory("UT050-06")]
    public async Task UT050_06_CreateAsync_SuffixOnly_AddsActorPrefix()
    {
        // Arrange: mã chỉ có hậu tố và actor là CUSTOMER.
        // Act: tạo định nghĩa vi phạm.
        // Assert: mã được thêm tiền tố CUSTOMER.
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

    // Mục đích: kiểm tra CreateViolationBehavior theo kịch bản mã tiền tố SUPPORTER nhưng actor là CUSTOMER.
    [TestMethod]
    [TestCategory("UT050-07")]
    public async Task UT050_07_CreateAsync_MismatchedActorPrefix_RejectsWithoutSave()
    {
        // Arrange: mã tiền tố SUPPORTER nhưng actor là CUSTOMER.
        // Act: tạo định nghĩa vi phạm.
        // Assert: báo lỗi và không lưu.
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

    // Mục đích: kiểm tra DeleteViolationBehavior theo kịch bản định nghĩa có dữ liệu phụ thuộc.
    [TestMethod]
    [TestCategory("UT052-02")]
    public async Task UT052_02_DeleteAsync_ReferencedDefinition_DeactivatesInstead()
    {
        // Arrange: định nghĩa có dữ liệu phụ thuộc.
        // Act: xóa định nghĩa.
        // Assert: dịch vụ chuyển inactive thay vì xóa vật lý.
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

    // Mục đích: kiểm tra DeleteViolationBehavior theo kịch bản định nghĩa không có dữ liệu phụ thuộc.
    [TestMethod]
    [TestCategory("UT052-01")]
    public async Task UT052_01_DeleteAsync_EligibleDefinition_DeletesRecord()
    {
        // Arrange: định nghĩa không có dữ liệu phụ thuộc.
        // Act: xóa định nghĩa.
        // Assert: repository xóa bản ghi và trả deleted.
        var behavior = Behavior();
        var repository = new RepositoryStub { Current = behavior };
        var service = new ViolationBehaviorService(repository);

        var result = await service.DeleteAsync(behavior.BehaviorId);

        Assert.AreEqual("deleted", result.Action);
        Assert.AreSame(behavior, repository.Deleted);
        Assert.AreEqual(1, repository.DeleteOrDeactivateCallCount);
    }

    // Mục đích: kiểm tra DeleteViolationBehavior theo kịch bản ID định nghĩa không tồn tại.
    [TestMethod]
    [TestCategory("UT052-03")]
    public async Task UT052_03_DeleteAsync_MissingDefinition_RejectsWithoutDelete()
    {
        // Arrange: ID định nghĩa không tồn tại.
        // Act: xóa định nghĩa.
        // Assert: báo không tìm thấy và không xóa.
        var repository = new RepositoryStub();

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            new ViolationBehaviorService(repository).DeleteAsync(Guid.NewGuid()));

        Assert.IsNull(repository.Deleted);
        Assert.AreEqual(1, repository.DeleteOrDeactivateCallCount);
    }

    // Mục đích: kiểm tra DeleteViolationBehavior theo kịch bản ID rỗng.
    [TestMethod]
    [TestCategory("UT052-04")]
    public async Task UT052_04_DeleteAsync_EmptyId_RejectsBeforeRepository()
    {
        // Arrange: ID rỗng.
        // Act: xóa định nghĩa.
        // Assert: báo lỗi trước khi gọi repository.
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
