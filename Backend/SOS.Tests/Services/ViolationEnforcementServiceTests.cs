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
