using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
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
            Reason = "Detected SOS spam.",
            CreatedAt = DateTime.UtcNow
        };
        var repository = new Mock<IViolationEnforcementRepository>();
        repository.Setup(item => item.GetActivePenaltyByBehaviorCodeAsync(
                "CUSTOMER_SPAM_SOS", It.IsAny<CancellationToken>()))
            .ReturnsAsync(penalty);
        repository.Setup(item => item.ApplyAsync(
                null, userId, penalty.PenaltyId, null, "Detected SOS spam.",
                "automatic:spam-key", It.IsAny<CancellationToken>()))
            .ReturnsAsync((record, user));
        var service = new ViolationEnforcementService(repository.Object);

        var result = await service.ApplyAutomaticAsync(
            userId,
            "customer_spam_sos",
            "Detected SOS spam.",
            "spam-key");

        Assert.IsNotNull(result);
        Assert.AreEqual(record.ViolationRecordId, result.ViolationRecordId);
        repository.VerifyAll();
    }
}
