using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CredibilityAccessServiceTests
{
    [TestMethod]
    [TestCategory("UT216-01")]
    public async Task UT216_01_CheckAsync_ChangedScore_RereadsAccount()
    {
        // Arrange: Chuẩn bị điểm uy tín thay đổi giữa hai lần đọc.
        // Act: Gọi CheckAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh tra cứu lại tài khoản ở mỗi lần kiểm tra.
        var user = ActiveUser(49);
        var repository = new Mock<ICredibilityRepository>();
        repository
            .Setup(item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        var service = CreateService(repository.Object);

        var first = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate);
        user.CredibilityScore = 50;
        var second = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate);

        Assert.IsTrue(first.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Limit, first.AccessMode);
        Assert.IsTrue(second.IsAllowed);
        repository.Verify(
            item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [TestMethod]
    [TestCategory("UT217-01")]
    public async Task UT217_01_EnsureAllowedAsync_RestrictedRescue_ThrowsFeatureRestricted()
    {
        // Arrange: Chuẩn bị người hỗ trợ có 19 điểm.
        // Act: Gọi EnsureAllowedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả mã hạn chế khi nhận cứu hộ.
        var user = ActiveUser(19, "Supporter");
        var repository = RepositoryFor(user);
        var service = CreateService(repository.Object);

        var exception = await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.EnsureAllowedAsync(user.AppUserId, CredibilityFeatureCodes.RescueAccept));

        Assert.AreEqual(CredibilityAccessErrorCodes.FeatureRestricted, exception.Code);
    }

    [TestMethod]
    [TestCategory("UT216-02")]
    public async Task UT216_02_CheckAsync_PermanentSuspension_DeniesFeature()
    {
        // Arrange: Chuẩn bị tài khoản bị đình chỉ vĩnh viễn.
        // Act: Gọi CheckAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối truy cập.
        var user = ActiveUser(100);
        user.SuspensionIsPermanent = true;
        var service = CreateService(RepositoryFor(user).Object);

        var result = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CredibilityView);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Deny, result.AccessMode);
    }

    [TestMethod]
    [TestCategory("UT217-03")]
    public async Task UT217_03_EnsureAllowedAsync_SuspendedAccount_ReturnsStableErrorCode()
    {
        // Arrange: Chuẩn bị đình chỉ vẫn đang hiệu lực.
        // Act: Gọi EnsureAllowedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng mã AccountSuspended.
        var user = ActiveUser(100);
        user.SuspendedUntil = DateTime.UtcNow.AddHours(1);
        var service = CreateService(RepositoryFor(user).Object);

        var exception = await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.EnsureAllowedAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate));

        Assert.AreEqual(CredibilityAccessErrorCodes.AccountSuspended, exception.Code);
    }

    [TestMethod]
    [TestCategory("UT216-03")]
    public async Task UT216_03_CheckAsync_ExpiredSuspension_AllowsWithoutWorker()
    {
        // Arrange: Chuẩn bị đình chỉ tạm thời đã hết hạn.
        // Act: Gọi CheckAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh cho phép truy cập ngay.
        var user = ActiveUser(100);
        user.Status = "suspended";
        user.SuspendedUntil = DateTime.UtcNow.AddMinutes(-1);
        var service = CreateService(RepositoryFor(user).Object);

        var result = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate);

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, result.AccessMode);
    }

    [TestMethod]
    [TestCategory("UT216-04")]
    public async Task UT216_04_CheckAsync_PermanentSuspension_IgnoresExpiredTimestamp()
    {
        // Arrange: Chuẩn bị đình chỉ vĩnh viễn có mốc thời gian đã qua.
        // Act: Gọi CheckAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh vẫn từ chối truy cập.
        var user = ActiveUser(100);
        user.Status = "suspended";
        user.SuspensionIsPermanent = true;
        user.SuspendedUntil = DateTime.UtcNow.AddMinutes(-1);
        var service = CreateService(RepositoryFor(user).Object);

        var result = await service.CheckAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate);

        Assert.IsFalse(result.IsAllowed);
    }

    [TestMethod]
    [TestCategory("UT220-01")]
    public async Task UT220_01_GetCurrentAccessAsync_Customer_ReturnsApplicableFeatures()
    {
        // Arrange: Chuẩn bị tài khoản Customer đang hoạt động.
        // Act: Gọi GetCurrentAccessAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng chín tính năng và không chứa thao tác riêng cho Supporter.
        var user = ActiveUser(75);
        var repository = RepositoryFor(user);
        var service = CreateService(repository.Object);

        var result = await service.GetCurrentAccessAsync(user.AppUserId);

        var expected = CredibilityFeatureCodes.GetRestrictionAwareForActorType("Customer");
        Assert.AreEqual(9, expected.Count);
        Assert.AreEqual(expected.Count, result.Count);
        CollectionAssert.AreEquivalent(
            expected.ToArray(),
            result.Select(item => item.FeatureCode).ToArray());
        Assert.IsTrue(result.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SupporterRegister));
        Assert.IsFalse(result.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SupporterAvailability));
        Assert.IsFalse(result.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SupporterAcceptRescue));
        repository.Verify(
            item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    [TestCategory("UT219-01")]
    public async Task UT219_01_GetAccessStatusAsync_RestrictedCustomer_ReturnsApplicableDecisions()
    {
        // Chức năng và mục đích: xem quyền truy cập hiện tại theo điểm uy tín của Customer.
        // Arrange: Customer có 35 điểm. Act: xem trạng thái truy cập. Assert: đúng cấp Restricted, ngưỡng và giới hạn từng chức năng.
        var user = ActiveUser(35);
        var repository = RepositoryFor(user);
        var service = CreateService(repository.Object);

        var result = await service.GetAccessStatusAsync(user.AppUserId);

        Assert.AreEqual(35, result.Score);
        Assert.AreEqual(nameof(CredibilityLevel.Restricted), result.Level);
        Assert.AreEqual(90, result.RequiredScoreForFullAccess);
        Assert.AreEqual(
            CredibilityFeatureCodes.GetRestrictionAwareForActorType("Customer").Count,
            result.Features.Count);
        Assert.IsTrue(result.Features.Single(item =>
            item.FeatureCode == CredibilityFeatureCodes.CommentCreate).IsAllowed);
        Assert.AreEqual(5, result.Features.Single(item =>
            item.FeatureCode == CredibilityFeatureCodes.CommentCreate).MaxUsage);
        Assert.IsFalse(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SosTrigger));
        Assert.IsFalse(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.MapRead));
        Assert.AreEqual(
            CredibilityAccessModes.LimitReview,
            result.Features.Single(item =>
                item.FeatureCode == CredibilityFeatureCodes.ReportCreate).AccessMode);
        repository.Verify(
            item => item.GetUserByIdAsync(user.AppUserId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [TestMethod]
    [TestCategory("UT218-01")]
    public async Task UT218_01_GetAccessPreviewAsync_SelectedScore_LeavesStoredScoreUnchanged()
    {
        // Arrange: Chuẩn bị xem thử điểm 20 trong khi điểm lưu là 85.
        // Act: Gọi GetAccessPreviewAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh chỉ xem trước và không thay dữ liệu hiện tại.
        var user = ActiveUser(85);
        var rules = new Mock<ICredibilityAccessRuleRepository>(MockBehavior.Strict);
        rules.Setup(repo => repo.GetEffectiveAsync(It.IsAny<string>(), 20, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CredibilityRestrictionRule?)null);
        var service = new CredibilityAccessService(RepositoryFor(user).Object, new CredibilityAccessPolicy(), rules.Object);

        var result = await service.GetAccessPreviewAsync(user.AppUserId, 20);

        Assert.AreEqual(20, result.Score);
        Assert.AreEqual(nameof(CredibilityLevel.Restricted), result.Level);
        var comments = result.Features.Single(item => item.FeatureCode == CredibilityFeatureCodes.CommentCreate);
        Assert.AreEqual(5, comments.MaxUsage);
        Assert.IsNull(comments.RemainingUsage);
        Assert.IsNull(comments.ResetAt);
        Assert.AreEqual(85, user.CredibilityScore);
        rules.Verify(repo => repo.GetEffectiveAsync(CredibilityFeatureCodes.CommentCreate, 20,
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT219-02")]
    public async Task UT219_02_GetAccessStatusAsync_Supporter_ReturnsTenApplicableFeatures()
    {
        // Arrange: Chuẩn bị tài khoản Supporter có 49 điểm.
        // Act: Gọi GetAccessStatusAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng mười tính năng và không có đăng ký lại.
        var user = ActiveUser(49, "Supporter");
        var service = CreateService(RepositoryFor(user).Object);

        var result = await service.GetAccessStatusAsync(user.AppUserId);

        Assert.AreEqual(10, result.Features.Count);
        CollectionAssert.AreEquivalent(
            CredibilityFeatureCodes.GetRestrictionAwareForActorType("Supporter").ToArray(),
            result.Features.Select(item => item.FeatureCode).ToArray());
        Assert.IsFalse(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SupporterRegister));
        Assert.IsTrue(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SupporterAvailability));
        Assert.IsTrue(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.SupporterAcceptRescue));
        Assert.IsFalse(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.ActiveRescueUpdate));
        Assert.IsFalse(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.PublicEvidenceCreate));
        Assert.IsFalse(result.Features.Any(item =>
            item.FeatureCode == CredibilityFeatureCodes.PublicEvidenceUpdate));
    }

    [TestMethod]
    [TestCategory("UT217-02")]
    public async Task UT217_02_EnsureAllowedAsync_WrongRole_DeniesSupporterFeature()
    {
        // Arrange: Chuẩn bị Customer yêu cầu chức năng chỉ dành cho Supporter.
        // Act: Gọi EnsureAllowedAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối theo vai trò.
        var customer = ActiveUser(100, "Customer");
        var service = CreateService(RepositoryFor(customer).Object);

        var exception = await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            service.EnsureAllowedAsync(
                customer.AppUserId,
                CredibilityFeatureCodes.SupporterAvailability));

        StringAssert.Contains(exception.Message, "not available for Customer accounts");
    }

    [TestMethod]
    [TestCategory("UT203-01")]
    public void UT203_01_GetForActorType_CommunityCatalog_OmitsStaffDangerZoneWrite()
    {
        // Arrange: Chuẩn bị danh sách tính năng của Customer và Supporter.
        // Act: Gọi GetForActorType với dữ liệu của từng trường hợp.
        // Assert: Xác minh không hiển thị thao tác sửa vùng nguy hiểm dành cho nhân viên.
        Assert.IsFalse(CredibilityFeatureCodes.All.Contains("DANGER_ZONE_WRITE"));
        Assert.IsFalse(CredibilityFeatureCodes.GetForActorType("Customer")
            .Contains("DANGER_ZONE_WRITE"));
        Assert.IsFalse(CredibilityFeatureCodes.GetForActorType("Supporter")
            .Contains("DANGER_ZONE_WRITE"));
    }

    [TestMethod]
    [TestCategory("UT216-05")]
    public async Task UT216_05_CheckAsync_MissingUser_ReturnsNotFound()
    {
        // Arrange: Chuẩn bị không tìm thấy tài khoản.
        // Act: Gọi CheckAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả lỗi không tìm thấy.
        var repository = new Mock<ICredibilityRepository>();
        repository
            .Setup(item => item.GetUserByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppUser?)null);
        var service = CreateService(repository.Object);

        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
            service.CheckAsync(Guid.NewGuid(), CredibilityFeatureCodes.CommentCreate));
    }

    [TestMethod]
    [TestCategory("UT215-01")]
    public async Task UT215_01_CheckAndReserveUsageAsync_QuotaAvailable_UsesRequestId()
    {
        // Arrange: Chuẩn bị hạn mức còn chỗ với mã yêu cầu duy nhất.
        // Act: Gọi CheckAndReserveUsageAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh giữ chỗ theo mã yêu cầu và trả một lượt còn lại.
        var user = ActiveUser(35);
        var rule = RestrictedCommentRule();
        var rules = new Mock<ICredibilityAccessRuleRepository>();
        rules.Setup(item => item.GetEffectiveAsync(CredibilityFeatureCodes.CommentCreate, 35,
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rule);
        rules.Setup(item => item.GetUsageAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate,
                1440, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FeatureUsageStatus(3, DateTime.UtcNow.AddHours(2)));
        rules.Setup(item => item.ReserveUsageAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate,
                "request-123", 5, 1440, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FeatureUsageReservationResult(
                FeatureUsageReservationOutcome.Reserved, Guid.NewGuid(), 4, DateTime.UtcNow.AddHours(2)));
        var service = new CredibilityAccessService(
            RepositoryFor(user).Object, new CredibilityAccessPolicy(), rules.Object);

        var lease = await service.CheckAndReserveUsageAsync(
            user.AppUserId, CredibilityFeatureCodes.CommentCreate, "request-123");

        Assert.IsTrue(lease.UsageReserved);
        Assert.AreEqual(1, lease.Decision.RemainingUsage);
        rules.VerifyAll();
    }

    [TestMethod]
    [TestCategory("UT215-02")]
    public async Task UT215_02_CheckAndReserveUsageAsync_QuotaExhausted_ReturnsResetTime()
    {
        // Arrange: Chuẩn bị đã dùng hết hạn mức.
        // Act: Gọi CheckAndReserveUsageAsync với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối giữ chỗ và trả đúng thời điểm làm mới.
        var user = ActiveUser(35);
        var rule = RestrictedCommentRule();
        var resetAt = DateTime.UtcNow.AddMinutes(10);
        var rules = new Mock<ICredibilityAccessRuleRepository>();
        rules.Setup(item => item.GetEffectiveAsync(CredibilityFeatureCodes.CommentCreate, 35,
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rule);
        rules.Setup(item => item.GetUsageAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate,
                1440, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FeatureUsageStatus(5, resetAt));
        rules.Setup(item => item.ReserveUsageAsync(user.AppUserId, CredibilityFeatureCodes.CommentCreate,
                "request-456", 5, 1440, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FeatureUsageReservationResult(
                FeatureUsageReservationOutcome.LimitExceeded, null, 5, resetAt));
        var service = new CredibilityAccessService(
            RepositoryFor(user).Object, new CredibilityAccessPolicy(), rules.Object);

        var exception = await Assert.ThrowsExactlyAsync<CredibilityQuotaExceededException>(() =>
            service.CheckAndReserveUsageAsync(
                user.AppUserId, CredibilityFeatureCodes.CommentCreate, "request-456"));

        Assert.AreEqual(0, exception.Decision.RemainingUsage);
        Assert.AreEqual(resetAt, exception.Decision.ResetAt);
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

    private static AppUser ActiveUser(int score, string userType = "Customer") => new()
    {
        AppUserId = Guid.NewGuid(),
        CredibilityScore = score,
        Status = "active",
        UserType = userType
    };

    private static CredibilityRestrictionRule RestrictedCommentRule() => new()
    {
        RestrictionRuleId = Guid.NewGuid(),
        ActionCode = CredibilityFeatureCodes.CommentCreate,
        MinScore = 20,
        MaxScore = 49,
        AccessType = CredibilityAccessModes.Limit,
        MaxUsage = 5,
        WindowMinutes = 1440,
        IsActive = true,
        EffectiveFrom = DateTime.UtcNow.AddDays(-1),
        Version = 1
    };
}
