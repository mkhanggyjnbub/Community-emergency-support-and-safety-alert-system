using System.Linq.Expressions;
using Moq;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.Tests.Services;
[TestClass]
public sealed class ReportBehaviorServiceTests
{
    private readonly Guid user = Guid.NewGuid(), target = Guid.NewGuid(), behaviorId = Guid.NewGuid();
    private readonly Mock<IReportRepository> reports = new();
    private readonly Mock<IViolationBehaviorRepository> behaviors = new();
    private ReportService Service()
    {
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<AppUser, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { AppUserId = user, UserType = "Customer", Status = "active" });
        var comments = new Mock<ICommentRepository>();
        comments.Setup(r => r.FindTargetAsync("checkpoint", target, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentTargetData("checkpoint", target, "approved"));
        return new(reports.Object, comments.Object, TimeProvider.System, users.Object, behaviors: behaviors.Object);
    }
    [TestMethod]
    [TestCategory("UT292-53")]
    public async Task UT292_53_CreateAsync_CreateUsesCanonicalBehaviorNameAndPersistsCombinedReason_CreateUsesCanonicalBehaviorNameAndPersistsCombinedReason()
    {
        behaviors.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ViolationBehavior { BehaviorId = behaviorId, BehaviorName = "Thông tin sai lệch", IsActive = true });
        reports.Setup(r => r.CreateWithBehaviorAsync(user, "checkpoint", target, "Thông tin sai lệch - Wrong location", It.IsAny<DateTime>(), behaviorId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Report { ReportId = Guid.NewGuid(), Status = "pending" });
        await Service().CreateAsync(user, new("checkpoint", target, "  Wrong location  ") { BehaviorId = behaviorId }, default);
        reports.Verify(r => r.CreateWithBehaviorAsync(user, "checkpoint", target, "Thông tin sai lệch - Wrong location", It.IsAny<DateTime>(), behaviorId, null, It.IsAny<CancellationToken>()), Times.Once);
    }
    [TestMethod]
    [DataRow(false, DisplayName = "UT292_49_CreateAsync_CreateMissingOrInactiveBehaviorDoesNotPersistFalse_CreateMissingOrInactiveBehaviorDoesNotPersist")]
    [DataRow(true, DisplayName = "UT292_50_CreateAsync_CreateMissingOrInactiveBehaviorDoesNotPersistTrue_CreateMissingOrInactiveBehaviorDoesNotPersist")]
    public async Task Create_MissingOrInactiveBehaviorDoesNotPersist(bool missing)
    {
        behaviors.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(missing ? null : new ViolationBehavior { BehaviorId = behaviorId, BehaviorName = "Disabled", IsActive = false });
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(user, new("checkpoint", target, "Reason") { BehaviorId = behaviorId }, default));
        reports.VerifyNoOtherCalls();
    }
    [TestMethod]
    [TestCategory("UT292-52")]
    public async Task UT292_52_CreateAsync_CreateRejectsCombinedReasonLongerThan1000WithoutTruncating_CreateRejectsCombinedReasonLongerThan1000WithoutTruncating()
    {
        behaviors.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ViolationBehavior { BehaviorId = behaviorId, BehaviorName = "Behavior", IsActive = true });
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(user, new("checkpoint", target, new string('x', 995)) { BehaviorId = behaviorId }, default));
        reports.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT292-51")]
    public async Task UT292_51_CreateAsync_PreviouslyAutomaticBehavior_CanBeReportedForManualReview()
    {
        behaviors.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ViolationBehavior
            {
                BehaviorId = behaviorId,
                BehaviorCode = "CUSTOMER_SPAM_SOS",
                BehaviorName = "Repeated SOS Spamming",
                IsActive = true
            });
        reports.Setup(r => r.CreateWithBehaviorAsync(
                user,
                "checkpoint",
                target,
                "Repeated SOS Spamming - Reason",
                It.IsAny<DateTime>(),
                behaviorId,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Report { ReportId = Guid.NewGuid(), Status = "pending" });

        var result = await Service().CreateAsync(
            user,
            new CreateReportRequest("checkpoint", target, "Reason") { BehaviorId = behaviorId },
            default);

        Assert.AreEqual("pending", result.Status);
        reports.VerifyAll();
    }
}
