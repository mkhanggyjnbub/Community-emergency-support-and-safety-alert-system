using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using Moq;
using SOS.BLL.DTOs.SupporterRegistration;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.Policies.Credibility;
using SOS.DAL.Repositories.Models;
namespace SOS.Tests.Services;
[TestClass]
public sealed class SupporterRegistrationServiceTests
{
    [TestMethod]
    public async Task SubmissionNotifiesOnlyActiveDispatchersAndDuplicateDoesNotNotify()
    {
        var dispatcher = Guid.NewGuid(); var notices = new Mock<INotificationRepository>();
        var realtime = new Mock<SOS.BLL.Services.Interfaces.INotificationRealtimePublisher>();
        staff.Setup(s => s.GetStaffsAsync("Dispatcher", "active", null, It.IsAny<CancellationToken>())).ReturnsAsync([
            new Staff { StaffId = dispatcher, Position = "Dispatcher", Status = "active" },
            new Staff { StaffId = Guid.NewGuid(), Position = "Administrator", Status = "active" },
            new Staff { StaffId = Guid.NewGuid(), Position = "Dispatcher", Status = "inactive" }]);
        Notification? saved = null;
        notices.Setup(n => n.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => saved = n).Returns(Task.CompletedTask);
        var service = Service(notices: notices.Object, realtime: realtime.Object);
        var result = await service.CreateAsync(user.AppUserId, new("I want to help"), default);
        Assert.IsNotNull(saved); Assert.AreEqual(result.RegistrationId, saved.TargetId);
        Assert.IsTrue(saved.NotificationType.Length <= 30, "Notification type must fit the database column.");
        Assert.AreEqual(dispatcher, saved.NotificationRecipients.Single().StaffId);
        realtime.Verify(r => r.PublishToStaffAsync(dispatcher, It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(), It.IsAny<CancellationToken>()), Times.Once);
        registrations.Setup(r => r.HasPendingAsync(user.AppUserId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.CreateAsync(user.AppUserId, new("Again"), default));
        notices.Verify(n => n.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ReviewNotifiesApplicantWithCongratulationsOrRejectionReason(bool approve)
    {
        var actor = Guid.NewGuid(); var notices = new Mock<INotificationRepository>();
        var realtime = new Mock<SOS.BLL.Services.Interfaces.INotificationRealtimePublisher>();
        Notification? saved = null;
        notices.Setup(n => n.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => saved = n).Returns(Task.CompletedTask);
        var row = new SupporterRegistration { RegistrationId = Guid.NewGuid(), AppUserId = user.AppUserId, Status = "pending" };
        registrations.Setup(r => r.FindAsync(row.RegistrationId, It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(row);
        staff.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Staff { StaffId = actor, Position = "Dispatcher", Status = "active" });
        var service = Service(notices: notices.Object, realtime: realtime.Object);
        await service.ReviewAsync(row.RegistrationId, actor, approve, "Please provide more information", default);
        Assert.IsNotNull(saved); Assert.AreEqual(user.AppUserId, saved.NotificationRecipients.Single().AppUserId);
        Assert.IsTrue(saved.NotificationType.Length <= 30);
        StringAssert.Contains(saved.Content, approve ? "Congratulations!" : "Reason: Please provide more information");
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.ReviewAsync(row.RegistrationId, actor, approve, "Please provide more information", default));
        notices.Verify(n => n.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()), Times.Once);
        realtime.Verify(r => r.PublishToUserAsync(user.AppUserId, It.IsAny<SOS.BLL.DTOs.Notifications.NotificationResponse>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<ISupporterRegistrationRepository> registrations = new();
    private readonly Mock<IStaffRepository> staff = new();
    private readonly Mock<ILoginDeviceRepository> devices = new();
    private readonly Mock<IAuthTokenRepository> tokens = new();
    private readonly Mock<ISupporterLifecycleRepository> lifecycle = new();
    private readonly Mock<ISupporterPerformanceRepository> performance = new();
    private readonly AppUser user = new() { AppUserId = Guid.NewGuid(), UserType = "Customer", Status = "active" };
    private SupporterRegistrationService Service(bool verified = true, bool pending = false, INotificationRepository? notices = null, SOS.BLL.Services.Interfaces.INotificationRealtimePublisher? realtime = null, CredibilityAccessPolicy? policy = null)
    {
        users.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<AppUser,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(user);
        users.Setup(r=>r.ExistsAsync(It.IsAny<Expression<Func<AppUser,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(verified);
        registrations.Setup(r=>r.HasPendingAsync(user.AppUserId,It.IsAny<CancellationToken>())).ReturnsAsync(pending);
        var work = new Mock<IAuthUnitOfWork>();
        work.Setup(w=>w.ExecuteAsync(It.IsAny<string>(),It.IsAny<Func<CancellationToken,Task<SupporterRegistrationResponse>>>(),It.IsAny<CancellationToken>()))
            .Returns((string key, Func<CancellationToken,Task<SupporterRegistrationResponse>> action, CancellationToken ct)=>action(ct));
        return new(users.Object, registrations.Object, work.Object, staff.Object, devices.Object, tokens.Object,
            performance.Object, notices, realtime, credibilityPolicy: policy, lifecycle: lifecycle.Object);
    }
    [TestMethod]
    [TestCategory("UT161-C01")]
    public async Task VerifiedCustomerCreatesPendingApplicationWithoutChangingRole()
    {
        var result = await Service().CreateAsync(user.AppUserId,new("  Help nearby people  "),default);
        Assert.AreEqual("pending",result.Status); Assert.AreEqual("Help nearby people",result.Reason); Assert.AreEqual("Customer",user.UserType);
        registrations.Verify(r=>r.Add(It.Is<SupporterRegistration>(s=>s.AppUserId==user.AppUserId && s.Status=="pending" && s.ReviewedByStaffId==null)),Times.Once);
    }
    [TestMethod]
    [TestCategory("UT161-C02")]
    public async Task UnverifiedCustomerCannotApply()
    {
        await Assert.ThrowsExactlyAsync<ForbiddenException>(()=>Service(false).CreateAsync(user.AppUserId,new(null),default));
        registrations.Verify(r=>r.Add(It.IsAny<SupporterRegistration>()),Times.Never);
    }
    [TestMethod]
    public async Task CustomerBelowFiftyCannotApplyAndStateDisablesApplication()
    {
        user.CredibilityScore = 49;
        var service = Service(policy: new CredibilityAccessPolicy());

        Assert.IsFalse((await service.GetStateAsync(user.AppUserId, default)).CanApply);
        await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.CreateAsync(user.AppUserId, new(null), default));
        registrations.Verify(r => r.Add(It.IsAny<SupporterRegistration>()), Times.Never);
    }
    [TestMethod]
    public async Task PendingAndSupporterAccountsCannotCreateAnotherApplication()
    {
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>Service(true,true).CreateAsync(user.AppUserId,new(null),default));
        user.UserType="Supporter";
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>Service().CreateAsync(user.AppUserId,new(null),default));
        registrations.Verify(r=>r.Add(It.IsAny<SupporterRegistration>()),Times.Never);
    }
    [TestMethod]
    public async Task RejectedApplicationCanBeResubmittedButOversizedReasonCannot()
    {
        var service=Service();
        registrations.Setup(r=>r.LatestAsync(user.AppUserId,It.IsAny<CancellationToken>())).ReturnsAsync(new SupporterRegistration { Status="rejected" });
        Assert.IsTrue((await service.GetStateAsync(user.AppUserId,default)).CanApply);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.CreateAsync(user.AppUserId,new(new string('x',1001)),default));
        Assert.AreEqual("pending",(await service.CreateAsync(user.AppUserId,new(null),default)).Status);
    }

    [TestMethod]
    public async Task EligibleDemotedCustomerCreatesReinstatementApplicationLinkedToJsonEvent()
    {
        user.UserType = "Customer";
        user.SupporterStatus = "demoted";
        user.CredibilityScore = 80;
        var demotedAt = DateTime.UtcNow.AddDays(-31);
        var eventId = Guid.NewGuid();
        var json = SupporterLifecycleJson.Append(null, new SupporterLifecycleEvent(
            eventId, "automatic_demotion", "Supporter", "active",
            "Customer", "demoted", 29, 75, null, null, null,
            "LOW_SUPPORT_POINTS", "Balance dropped below 30.", null,
            demotedAt, "demotion:eligible"), demotedAt);
        lifecycle.Setup(item => item.GetRegistrationDataAsync(
                user.AppUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SupporterLifecycleRegistrationData(29, json));

        var result = await Service().CreateAsync(
            user.AppUserId, new("I have completed the waiting period."), default);

        Assert.AreEqual("reinstatement", result.ApplicationType);
        Assert.AreEqual(eventId, result.DemotionEventId);
        Assert.AreEqual(29, result.SupportPointsAtSubmission);
        Assert.AreEqual(80, result.CredibilityScoreAtSubmission);
        registrations.Verify(item => item.Add(It.Is<SupporterRegistration>(registration =>
            registration.ApplicationType == "reinstatement" &&
            registration.DemotionEventId == eventId)), Times.Once);
    }

    [TestMethod]
    public async Task DemotedCustomerBeforeCooldownCannotReapply()
    {
        user.UserType = "Customer";
        user.SupporterStatus = "demoted";
        user.CredibilityScore = 100;
        var demotedAt = DateTime.UtcNow.AddDays(-29);
        var json = SupporterLifecycleJson.Append(null, new SupporterLifecycleEvent(
            Guid.NewGuid(), "automatic_demotion", "Supporter", "active",
            "Customer", "demoted", 29, 100, null, null, null,
            "LOW_SUPPORT_POINTS", "Demoted.", null,
            demotedAt, "demotion:cooldown"), demotedAt);
        lifecycle.Setup(item => item.GetRegistrationDataAsync(
                user.AppUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SupporterLifecycleRegistrationData(29, json));

        Assert.IsFalse((await Service().GetStateAsync(user.AppUserId, default)).CanApply);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() =>
            Service().CreateAsync(user.AppUserId, new(null), default));
    }
    [TestMethod]
    public async Task InactiveAccountCannotApply()
    {
        user.Status="suspended";
        await Assert.ThrowsExactlyAsync<ForbiddenException>(()=>Service().CreateAsync(user.AppUserId,new(null),default));
    }

    [TestMethod]
    [TestCategory("UT161-C03")]
    public async Task DispatcherApprovalPromotesAndRevokesOldRoleSessionsOnlyOnce()
    {
        var service=Service(); var admin=Guid.NewGuid();
        staff.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(new Staff { StaffId=admin,Position="Dispatcher",Status="active" });
        var row=new SupporterRegistration { RegistrationId=Guid.NewGuid(),AppUserId=user.AppUserId,Status="pending" };
        registrations.Setup(r=>r.FindAsync(row.RegistrationId,It.IsAny<bool>(),It.IsAny<CancellationToken>())).ReturnsAsync(row);
        var result=await service.ReviewAsync(row.RegistrationId,admin,true,"Eligibility verified",default);
        Assert.AreEqual("approved",result.Status);Assert.AreEqual("Supporter",user.UserType);Assert.AreEqual("active",user.SupporterStatus);
        Assert.AreEqual(admin,row.ReviewedByStaffId);Assert.IsNotNull(row.ReviewedAt);
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.ReviewAsync(row.RegistrationId,admin,true,"Eligibility verified",default));
        devices.Verify(r=>r.RevokeAllAsync(user.AppUserId,false,It.IsAny<DateTime>(),It.IsAny<CancellationToken>()),Times.Once);
        performance.Verify(repository => repository.InitializePointsIfMissingAsync(
            user.AppUserId, 80, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task DispatcherApprovalOfReinstatementSkipsInitialGrant()
    {
        user.SupporterStatus = "demoted";
        user.CredibilityScore = 100;
        var dispatcherId = Guid.NewGuid();
        var demotionId = Guid.NewGuid();
        var demotedAt = DateTime.UtcNow.AddDays(-31);
        var lifecycleData = SupporterLifecycleJson.Append(null, new SupporterLifecycleEvent(
            demotionId, "automatic_demotion", "Supporter", "active", "Customer", "demoted",
            20, 100, null, null, null, "LOW_SUPPORT_POINTS", "Demoted.", null,
            demotedAt, "demotion:approved-reinstatement"), demotedAt);
        var registration = new SupporterRegistration
        {
            RegistrationId = Guid.NewGuid(),
            AppUserId = user.AppUserId,
            ApplicationType = "reinstatement",
            DemotionEventId = demotionId,
            Status = "pending"
        };
        lifecycle.Setup(repo => repo.GetRegistrationDataAsync(user.AppUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SupporterLifecycleRegistrationData(20, lifecycleData));
        registrations.Setup(repo => repo.FindAsync(registration.RegistrationId, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(registration);
        staff.Setup(repo => repo.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Staff { StaffId = dispatcherId, Position = "Dispatcher", Status = "active" });

        var service = Service();
        var response = await service.ReviewAsync(registration.RegistrationId, dispatcherId, true, "Eligible", default);

        Assert.AreEqual("approved", response.Status);
        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            service.ReviewAsync(registration.RegistrationId, dispatcherId, true, "Eligible", default));
        lifecycle.Verify(repo => repo.ReinstateAsync(user, registration, dispatcherId, "Eligible",
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        performance.Verify(repo => repo.InitializePointsIfMissingAsync(
            It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }
    [TestMethod]
    public async Task AdministratorCannotReviewAndRejectionRequiresReason()
    {
        var service=Service();var actor=Guid.NewGuid();
        var row=new SupporterRegistration { RegistrationId=Guid.NewGuid(),AppUserId=user.AppUserId,Status="pending" };
        registrations.Setup(r=>r.FindAsync(row.RegistrationId,It.IsAny<bool>(),It.IsAny<CancellationToken>())).ReturnsAsync(row);
        staff.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(new Staff { StaffId=actor,Position="Administrator",Status="active" });
        await Assert.ThrowsExactlyAsync<ForbiddenException>(()=>service.ReviewAsync(row.RegistrationId,actor,true,"Eligibility verified",default));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.ReviewAsync(row.RegistrationId,actor,false," ",default));
        staff.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(new Staff { StaffId=actor,Position="Dispatcher",Status="active" });
        var result=await service.ReviewAsync(row.RegistrationId,actor,false," Need more information ",default);
        Assert.AreEqual("rejected",result.Status);Assert.AreEqual("Need more information",result.RejectionReason);Assert.AreEqual("Customer",user.UserType);
        devices.Verify(r=>r.RevokeAllAsync(It.IsAny<Guid>(),It.IsAny<bool>(),It.IsAny<DateTime>(),It.IsAny<CancellationToken>()),Times.Never);
    }
    [TestMethod]
    public async Task ApplicationDetailIsScopedToOwnerAndFiltersAreValidated()
    {
        var service=Service();var id=Guid.NewGuid();var owner=Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(()=>service.DetailAsync(id,owner,default));
        registrations.Verify(r=>r.DetailAsync(id,owner,It.IsAny<CancellationToken>()),Times.Once);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.ListAsync("unknown",null,1,20,default));
    }
    [TestMethod]
    public void DetailAndListProjectionUsesExistingTablesAndTranslatesToSql()
    {
        using var db=new SOS.DAL.Database.SosDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<SOS.DAL.Database.SosDbContext>().UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused",o=>o.UseNetTopologySuite()).Options);
        var query=new SOS.DAL.Repositories.Implementations.SupporterRegistrationRepository(db).Info().Where(x=>x.Registration.Status=="pending").OrderBy(x=>x.Registration.SubmittedAt).Take(20);
        var sql=query.ToQueryString();StringAssert.Contains(sql,"supporter_registration");StringAssert.Contains(sql,"EXISTS");StringAssert.Contains(sql,"LEFT JOIN");
    }
}
