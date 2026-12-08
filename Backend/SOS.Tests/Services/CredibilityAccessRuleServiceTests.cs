using System.Linq.Expressions;
using Moq;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Exceptions;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CredibilityAccessRuleServiceTests
{
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly Guid _ruleId = Guid.NewGuid();
    private readonly Mock<ICredibilityAccessRuleRepository> _rules = new();
    private readonly Mock<IStaffRepository> _staff = new();

    [TestInitialize]
    public void Initialize()
    {
        _staff.Setup(item => item.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Staff { StaffId = _staffId, Position = "Administrator", Status = "active" });
        _rules.Setup(item => item.GetByIdAsync(_ruleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Rule());
    }

    [TestMethod]
    [TestCategory("UT212-01")]
    public async Task UT212_01_GetAllAsync_Administrator_ReturnsConfiguredThresholds()
    {
        // Arrange: Administrator active và quy tắc giới hạn 5 lượt cho mức uy tín Restricted.
        _rules.Setup(item => item.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<CredibilityRestrictionRule>)[Rule()]);

        // Act: quản trị viên xem danh sách quy tắc truy cập.
        var result = await Service().GetAllAsync(_staffId);

        // Assert: mã chức năng, ngưỡng điểm và hạn mức khớp cấu hình.
        Assert.HasCount(1, result);
        Assert.AreEqual(CredibilityFeatureCodes.CommentCreate, result[0].FeatureCode);
        Assert.AreEqual(20, result[0].MinScore);
        Assert.AreEqual(49, result[0].MaxScore);
        Assert.AreEqual(5, result[0].MaxUsage);
    }

    [TestMethod]
    [TestCategory("UT212-02")]
    public async Task UT212_02_GetAllAsync_Dispatcher_RejectsBeforeQuery()
    {
        // Arrange: Dispatcher không có quyền quản trị quy tắc.
        _staff.Setup(item => item.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Staff { StaffId = _staffId, Position = "Dispatcher", Status = "active" });

        // Act/Assert: từ chối trước khi đọc repository.
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => Service().GetAllAsync(_staffId));
        _rules.Verify(item => item.GetAllAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT213-01")]
    public async Task UT213_01_GetHistoryAsync_Administrator_ReturnsVersionTransition()
    {
        // Arrange: quy tắc tồn tại với một lần thay đổi từ phiên bản 2 lên 3.
        var historyId = Guid.NewGuid();
        _rules.Setup(item => item.GetHistoryAsync(_ruleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<CredibilityRestrictionRuleHistory>)[new()
            {
                HistoryId = historyId, RestrictionRuleId = _ruleId, PreviousVersion = 2,
                NewVersion = 3, OldValues = "old", NewValues = "new",
                UpdatedByStaffId = _staffId, UpdatedByStaff = new Staff { FullName = "Admin" }
            }]);

        // Act: quản trị viên xem lịch sử quy tắc.
        var result = await Service().GetHistoryAsync(_ruleId, _staffId);

        // Assert: phiên bản, nội dung thay đổi và người sửa được trả đúng.
        Assert.HasCount(1, result);
        Assert.AreEqual(historyId, result[0].HistoryId);
        Assert.AreEqual(2, result[0].PreviousVersion);
        Assert.AreEqual(3, result[0].NewVersion);
        Assert.AreEqual("Admin", result[0].UpdatedByStaffName);
    }

    [TestMethod]
    [TestCategory("UT213-02")]
    public async Task UT213_02_GetHistoryAsync_MissingRule_ReturnsNotFound()
    {
        // Arrange: quy tắc được yêu cầu không còn trong repository.
        _rules.Setup(item => item.GetByIdAsync(_ruleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((CredibilityRestrictionRule?)null);

        // Act/Assert: trả not found và không đọc lịch sử của quy tắc không tồn tại.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetHistoryAsync(_ruleId, _staffId));
        _rules.Verify(item => item.GetHistoryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT214-03")]
    public async Task UT214_03_UpdateAsync_NonAdministrator_IsRejectedBeforeWrite()
    {
        _staff.Setup(item => item.FirstOrDefaultAsync(
                It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Staff { StaffId = _staffId, Position = "Dispatcher", Status = "active" });

        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
            Service().UpdateAsync(_ruleId, _staffId, Request()));

        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT214-02")]
    public async Task UT214_02_UpdateAsync_LimitWithoutPositiveQuota_IsRejectedBeforeWrite()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAsync(_ruleId, _staffId, Request(maximum: 0)));

        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT214-04")]
    public async Task UT214_04_UpdateAsync_NotificationHtml_IsRejectedBeforeWrite()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAsync(_ruleId, _staffId, Request(content: "<script>alert(1)</script>")));

        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT214-06")]
    public async Task UT214_06_UpdateAsync_UnchangedPolicy_DoesNotRequireOrQueueNotification()
    {
        var request = Request(maximum: 5, title: "", content: "");

        var result = await Service().UpdateAsync(_ruleId, _staffId, request);

        Assert.IsFalse(result.Changed);
        Assert.IsFalse(result.NotificationQueued);
        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT214-01")]
    public async Task UT214_01_UpdateAsync_ChangedPolicy_QueuesNotification()
    {
        // Chức năng và mục đích: Administrator cập nhật quy tắc truy cập uy tín có version.
        // Arrange: quy tắc version 3 giới hạn 5 lượt. Act: tăng lên 6. Assert: version 4 và một thông báo được đưa vào hàng đợi.
        var notificationId = Guid.NewGuid();
        var updated = Rule();
        updated.MaxUsage = 6;
        updated.Version = 4;
        _rules.Setup(item => item.UpdateAsync(_ruleId, _staffId,
                It.Is<CredibilityAccessRuleUpdate>(change => change.MaxUsage == 6
                    && change.ExpectedVersion == 3
                    && change.NotificationTitle == "Policy changed"),
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CredibilityAccessRuleUpdateResult(
                CredibilityAccessRuleUpdateOutcome.Updated, updated, notificationId));

        var result = await Service().UpdateAsync(_ruleId, _staffId, Request(maximum: 6));

        Assert.IsTrue(result.Changed);
        Assert.IsTrue(result.NotificationQueued);
        Assert.AreEqual(notificationId, result.NotificationId);
        Assert.AreEqual(4, result.Rule.Version);
    }

    [TestMethod]
    [TestCategory("UT214-05")]
    public async Task UT214_05_UpdateAsync_StaleVersion_ReturnsConflictWithoutWriteOrNotification()
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            Service().UpdateAsync(_ruleId, _staffId, Request(maximum: 6, version: 2)));

        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private CredibilityAccessRuleService Service() =>
        new(_rules.Object, _staff.Object, TimeProvider.System);

    private UpdateCredibilityAccessRuleRequest Request(int? maximum = 6, int version = 3,
        string title = "Policy changed", string content = "The comment quota was updated.") =>
        new(CredibilityFeatureCodes.CommentCreate, "Restricted", CredibilityAccessModes.Limit,
            maximum, 1440, true, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            "Restricted comment quota", title, content, version);

    private CredibilityRestrictionRule Rule() => new()
    {
        RestrictionRuleId = _ruleId,
        ActionCode = CredibilityFeatureCodes.CommentCreate,
        MinScore = 20,
        MaxScore = 49,
        AccessType = CredibilityAccessModes.Limit,
        MaxUsage = 5,
        WindowMinutes = 1440,
        IsActive = true,
        EffectiveFrom = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
        Description = "Restricted comment quota",
        UpdatedByStaffId = _staffId,
        UpdatedAt = DateTime.UtcNow,
        Version = 3
    };
}
