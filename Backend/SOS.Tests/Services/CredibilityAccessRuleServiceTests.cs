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
    public async Task Update_NonAdministrator_IsRejectedBeforeWrite()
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
    public async Task Update_LimitWithoutPositiveQuota_IsRejectedBeforeWrite()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAsync(_ruleId, _staffId, Request(maximum: 0)));

        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task Update_NotificationHtml_IsRejectedBeforeWrite()
    {
        await Assert.ThrowsExactlyAsync<RequestValidationException>(() =>
            Service().UpdateAsync(_ruleId, _staffId, Request(content: "<script>alert(1)</script>")));

        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task Update_UnchangedPolicy_DoesNotRequireOrQueueNotification()
    {
        var request = Request(maximum: 5, title: "", content: "");

        var result = await Service().UpdateAsync(_ruleId, _staffId, request);

        Assert.IsFalse(result.Changed);
        Assert.IsFalse(result.NotificationQueued);
        _rules.Verify(item => item.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CredibilityAccessRuleUpdate>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task Update_ChangedPolicy_QueuesOneNotificationWithStaffIdentity()
    {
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
    public async Task Update_StaleVersion_ReturnsConflictWithoutWriteOrNotification()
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
