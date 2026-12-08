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
    [TestCategory("UT382-04")]
    public void UT382_04_ValidateTargetActor_ValidateTargetActorAllowsMatchingSupporter_ValidateTargetActorAllowsMatchingSupporter()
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
    [TestCategory("UT382-03")]
    public void UT382_03_ValidateTargetActor_ValidateTargetActorAllowsGeneralBehaviorForCustomer_ValidateTargetActorAllowsGeneralBehaviorForCustomer()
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
    [TestCategory("UT382-05")]
    public void UT382_05_ValidateTargetActor_ValidateTargetActorRejectsBehaviorForDifferentActorType_ValidateTargetActorRejectsBehaviorForDifferentActorType()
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
    [TestCategory("UT382-06")]
    public void UT382_06_ValidateTargetActor_ValidateTargetActorRejectsUnsupportedConfiguration_ValidateTargetActorRejectsUnsupportedConfiguration()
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
    [TestCategory("UT382-01")]
    public void UT382_01_ValidateTargetActor_CalculateAppliedDeductionCapsDeductionAtCurrentBalance_CalculateAppliedDeductionCapsDeductionAtCurrentBalance()
    {
        var applied = ViolationEnforcementRepository.CalculateAppliedDeduction(30, 12);

        Assert.AreEqual(12, applied);
    }

    [TestMethod]
    [TestCategory("UT382-02")]
    public void UT382_02_ValidateTargetActor_CalculateAppliedDeductionUsesConfiguredDeductionWhenBalanceIsEnough_CalculateAppliedDeductionUsesConfiguredDeductionWhenBalanceIsEnough()
    {
        var applied = ViolationEnforcementRepository.CalculateAppliedDeduction(30, 40);

        Assert.AreEqual(30, applied);
    }
}
