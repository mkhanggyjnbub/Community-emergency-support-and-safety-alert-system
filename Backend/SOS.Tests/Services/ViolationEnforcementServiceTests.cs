using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ViolationEnforcementServiceTests
{
    [TestMethod]
    public async Task ApplyAutomaticAsync_UsesActiveBehaviorPenaltyAndNullStaffHandler()
    {
        var userId = Guid.NewGuid();
        var penalty = new Penalty
        {
            PenaltyId = Guid.NewGuid(),
            BehaviorId = Guid.NewGuid(),
            Behavior = new ViolationBehavior
            {
                BehaviorId = Guid.NewGuid(),
                BehaviorCode = "CUSTOMER_SPAM_SOS",
                IsActive = true
            },
            IsActive = true
        };
        var user = new AppUser { AppUserId = userId, CredibilityScore = 85 };
        var record = new ViolationRecord
        {
            ViolationRecordId = Guid.NewGuid(),
            UserId = userId,
            BehaviorId = penalty.BehaviorId,
            PenaltyId = penalty.PenaltyId,
            Status = "valid",
            AppliedSupportPointDeduction = 12,
            Reason = "Detected SOS spam.",
            CreatedAt = DateTime.UtcNow
        };
        var repository = new Mock<IViolationEnforcementRepository>();
        var notifier = new Mock<ICredibilitySupportNotifier>();
        repository.Setup(item => item.GetActivePenaltyByBehaviorCodeAsync(
                "CUSTOMER_SPAM_SOS", It.IsAny<CancellationToken>()))
            .ReturnsAsync(penalty);
        repository.Setup(item => item.ApplyAsync(
                null, userId, penalty.PenaltyId, penalty.BehaviorId, null, "Detected SOS spam.",
                "automatic:spam-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync((record, user));
        var service = new ViolationEnforcementService(repository.Object, notifier.Object);

        var result = await service.ApplyAutomaticAsync(
            userId,
            "customer_spam_sos",
            "Detected SOS spam.",
            "spam-key");

        Assert.IsNotNull(result);
        Assert.AreEqual(record.ViolationRecordId, result.ViolationRecordId);
        Assert.AreEqual(12, result.AppliedSupportPointDeduction);
        repository.VerifyAll();
        notifier.Verify(item => item.NotifyViolationAppliedAsync(
            null,
            userId,
            record.ViolationRecordId,
            record.AppliedCredibilityDeduction,
            record.AppliedSupportPointDeduction,
            user.CredibilityScore,
            record.AppliedSuspensionMinutes,
            record.AppliedPermanentSuspension,
            record.Reason,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ApplyAutomaticAsync_WhenCredibilityWasDeducted_PassesPreviousAndNewScoresToLevelChangeService()
    {
        var userId = Guid.NewGuid();
        var behaviorId = Guid.NewGuid();
        var penalty = new Penalty
        {
            PenaltyId = Guid.NewGuid(),
            BehaviorId = behaviorId,
            Behavior = new ViolationBehavior
            {
                BehaviorId = behaviorId,
                BehaviorCode = "CUSTOMER_SPAM_SOS",
                IsActive = true
            },
            IsActive = true
        };
        var user = new AppUser { AppUserId = userId, CredibilityScore = 49 };
        var record = new ViolationRecord
        {
            ViolationRecordId = Guid.NewGuid(),
            UserId = userId,
            BehaviorId = behaviorId,
            PenaltyId = penalty.PenaltyId,
            Status = "valid",
            AppliedCredibilityDeduction = 2,
            Reason = "Detected SOS spam.",
            CreatedAt = DateTime.UtcNow
        };
        var repository = new Mock<IViolationEnforcementRepository>();
        repository.Setup(item => item.GetActivePenaltyByBehaviorCodeAsync(
                "CUSTOMER_SPAM_SOS", It.IsAny<CancellationToken>()))
            .ReturnsAsync(penalty);
        repository.Setup(item => item.ApplyAsync(
                null, userId, penalty.PenaltyId, behaviorId, null, "Detected SOS spam.",
                "automatic:spam-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync((record, user));
        var levelChanges = new Mock<ICredibilityLevelChangeService>();
        var service = new ViolationEnforcementService(
            repository.Object,
            levelChangeService: levelChanges.Object);

        await service.ApplyAutomaticAsync(
            userId,
            "CUSTOMER_SPAM_SOS",
            "Detected SOS spam.",
            "spam-key");

        levelChanges.Verify(service => service.NotifyIfLevelChangedAsync(
            userId,
            51,
            49,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public void ValidateTargetActor_AllowsMatchingSupporter()
    {
        var behavior = new ViolationBehavior
        {
            BehaviorCode = "SUPPORTER_ABANDON_MISSION",
            TargetActorType = "SUPPORTER"
        };
        var user = new AppUser { UserType = "Supporter" };

        ViolationEnforcementRepository.ValidateTargetActor(behavior, user);
    }

    [TestMethod]
    public void ValidateTargetActor_AllowsGeneralBehaviorForCustomer()
    {
        var behavior = new ViolationBehavior
        {
            BehaviorCode = "GENERAL_ABUSIVE_COMMUNICATION",
            TargetActorType = "GENERAL"
        };
        var user = new AppUser { UserType = "Customer" };

        ViolationEnforcementRepository.ValidateTargetActor(behavior, user);
    }

    [TestMethod]
    public void ValidateTargetActor_RejectsBehaviorForDifferentActorType()
    {
        var behavior = new ViolationBehavior
        {
            BehaviorCode = "CUSTOMER_FAKE_SOS",
            TargetActorType = "CUSTOMER"
        };
        var user = new AppUser { UserType = "Supporter" };

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() =>
            ViolationEnforcementRepository.ValidateTargetActor(behavior, user));

        StringAssert.Contains(exception.Message, "applies to CUSTOMER accounts");
    }

    [TestMethod]
    public void ValidateTargetActor_RejectsUnsupportedConfiguration()
    {
        var behavior = new ViolationBehavior
        {
            BehaviorCode = "UNKNOWN_RULE",
            TargetActorType = "UNKNOWN"
        };
        var user = new AppUser { UserType = "Customer" };

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ViolationEnforcementRepository.ValidateTargetActor(behavior, user));
    }

    [TestMethod]
    public void CalculateAppliedDeduction_CapsDeductionAtCurrentBalance()
    {
        var applied = ViolationEnforcementRepository.CalculateAppliedDeduction(30, 12);

        Assert.AreEqual(12, applied);
    }

    [TestMethod]
    public void CalculateAppliedDeduction_UsesConfiguredDeductionWhenBalanceIsEnough()
    {
        var applied = ViolationEnforcementRepository.CalculateAppliedDeduction(30, 40);

        Assert.AreEqual(30, applied);
    }
}
