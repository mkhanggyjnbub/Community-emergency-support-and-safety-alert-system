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
    [TestCategory("UT341-03")]
    public async Task UT341_03_CreateAsync_SubmitAndDuplicate_NotifiesActiveDispatcherOnce()
    {
        // Chức năng và mục đích: RegisterAsSupporter_SubmitAndDuplicate_NotifiesActiveDispatcherOnce; kiểm tra khi Customer hợp lệ và danh sách staff có trạng thái khác nhau.
        // Arrange: Customer hợp lệ và danh sách staff có trạng thái khác nhau. Act: gửi đơn rồi gửi trùng. Assert: chỉ Dispatcher active nhận thông báo một lần.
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
    [TestCategory("UT344-02")]
    public async Task UT344_02_ReviewAsync_ApprovedApplication_NotifiesApplicant()
    {
        // Chức năng và mục đích: xét duyệt đơn được chấp thuận và gửi đúng thông báo.
        // Arrange: đơn pending và Dispatcher hợp lệ. Act: duyệt chấp thuận. Assert: chỉ người nộp nhận thông báo chúc mừng một lần.
        await ReviewNotifiesApplicantWithCongratulationsOrRejectionReason(true);
    }

    [TestMethod]
    [TestCategory("UT344-03")]
    public async Task UT344_03_ReviewAsync_RejectedApplication_NotifiesReason()
    {
        // Chức năng và mục đích: xét duyệt từ chối đơn và gửi lý do.
        // Arrange: đơn pending và Dispatcher hợp lệ. Act: từ chối. Assert: chỉ người nộp nhận lý do một lần.
        await ReviewNotifiesApplicantWithCongratulationsOrRejectionReason(false);
    }

    private async Task ReviewNotifiesApplicantWithCongratulationsOrRejectionReason(bool approve)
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
    [TestCategory("UT341-01")]
    public async Task UT341_01_CreateAsync_VerifiedCustomer_CreatesPendingApplication()
    {
        // Chức năng và mục đích: RegisterAsSupporter_VerifiedCustomer_CreatesPendingApplication; kiểm tra khi Customer đã xác minh eKYC.
        // Arrange: Customer đã xác minh eKYC. Act: gửi đơn đăng ký. Assert: đơn pending và vai trò Customer giữ nguyên.
        var result = await Service().CreateAsync(user.AppUserId,new("  Help nearby people  "),default);
        Assert.AreEqual("pending",result.Status); Assert.AreEqual("Help nearby people",result.Reason); Assert.AreEqual("Customer",user.UserType);
        registrations.Verify(r=>r.Add(It.Is<SupporterRegistration>(s=>s.AppUserId==user.AppUserId && s.Status=="pending" && s.ReviewedByStaffId==null)),Times.Once);
    }
    [TestMethod]
    [TestCategory("UT341-02")]
    public async Task UT341_02_CreateAsync_UnverifiedCustomer_RejectsApplication()
    {
        // Chức năng và mục đích: RegisterAsSupporter_UnverifiedCustomer_RejectsApplication; kiểm tra khi Customer chưa xác minh eKYC.
        // Arrange: Customer chưa xác minh eKYC. Act: gửi đơn. Assert: bị từ chối và không lưu đơn.
        await Assert.ThrowsExactlyAsync<ForbiddenException>(()=>Service(false).CreateAsync(user.AppUserId,new(null),default));
        registrations.Verify(r=>r.Add(It.IsAny<SupporterRegistration>()),Times.Never);
    }
    [TestMethod]
    [TestCategory("UT343-01")]
    public async Task UT343_01_GetStateAsyncCreateAsync_LowCredibility_DisablesApplication()
    {
        // Chức năng và mục đích: ViewSupporterRegistrationStatus_LowCredibility_DisablesApplication; kiểm tra khi Customer có Credibility Score 49.
        // Arrange: Customer có Credibility Score 49. Act: xem trạng thái rồi gửi đơn. Assert: không thể đăng ký và không lưu đơn.
        user.CredibilityScore = 49;
        var service = Service(policy: new CredibilityAccessPolicy());

        Assert.IsFalse((await service.GetStateAsync(user.AppUserId, default)).CanApply);
        await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.CreateAsync(user.AppUserId, new(null), default));
        registrations.Verify(r => r.Add(It.IsAny<SupporterRegistration>()), Times.Never);
    }
    [TestMethod]
    [TestCategory("UT341-04")]
    public async Task UT341_04_CreateAsync_PendingOrSupporter_RejectsDuplicate()
    {
        // Chức năng và mục đích: RegisterAsSupporter_PendingOrSupporter_RejectsDuplicate; kiểm tra khi đã có đơn pending hoặc đã là Supporter.
        // Arrange: đã có đơn pending hoặc đã là Supporter. Act: gửi đơn mới. Assert: bị từ chối và không thêm đơn.
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>Service(true,true).CreateAsync(user.AppUserId,new(null),default));
        user.UserType="Supporter";
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>Service().CreateAsync(user.AppUserId,new(null),default));
        registrations.Verify(r=>r.Add(It.IsAny<SupporterRegistration>()),Times.Never);
    }
    [TestMethod]
    [TestCategory("UT343-02")]
    public async Task UT343_02_GetStateAsyncCreateAsync_RejectedAndLongReason_AllowsOnlyValidResubmit()
    {
        // Chức năng và mục đích: RegisterAsSupporter_RejectedAndLongReason_AllowsOnlyValidResubmit; kiểm tra khi đơn cũ bị từ chối.
        // Arrange: đơn cũ bị từ chối. Act: gửi lý do 1001 ký tự rồi gửi lý do hợp lệ. Assert: từ chối lý do quá dài; đơn hợp lệ pending.
        var service=Service();
        registrations.Setup(r=>r.LatestAsync(user.AppUserId,It.IsAny<CancellationToken>())).ReturnsAsync(new SupporterRegistration { Status="rejected" });
        Assert.IsTrue((await service.GetStateAsync(user.AppUserId,default)).CanApply);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.CreateAsync(user.AppUserId,new(new string('x',1001)),default));
        Assert.AreEqual("pending",(await service.CreateAsync(user.AppUserId,new(null),default)).Status);
    }

    [TestMethod]
    [TestCategory("UT341-05")]
    public async Task UT341_05_CreateAsync_EligibleDemotedCustomer_LinksReinstatementEvent()
    {
        // Chức năng và mục đích: RegisterAsSupporter_EligibleDemotedCustomer_LinksReinstatementEvent; kiểm tra khi Customer từng bị demote hơn 30 ngày và điểm đạt 80.
        // Arrange: Customer từng bị demote hơn 30 ngày và điểm đạt 80. Act: gửi đơn phục hồi. Assert: đơn reinstatement giữ tham chiếu sự kiện demotion.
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
    [TestCategory("UT343-03")]
    public async Task UT343_03_GetStateAsyncCreateAsync_CooldownActive_DisablesReapplication()
    {
        // Chức năng và mục đích: ViewSupporterRegistrationStatus_CooldownActive_DisablesReapplication; kiểm tra khi Customer bị demote chưa đủ 30 ngày.
        // Arrange: Customer bị demote chưa đủ 30 ngày. Act: xem trạng thái rồi nộp lại. Assert: không thể nộp đơn trong thời gian chờ.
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
    [TestCategory("UT341-06")]
    public async Task UT341_06_CreateAsync_InactiveAccount_RejectsApplication()
    {
        // Chức năng và mục đích: RegisterAsSupporter_InactiveAccount_RejectsApplication; kiểm tra khi tài khoản bị suspended.
        // Arrange: tài khoản bị suspended. Act: gửi đơn. Assert: bị từ chối.
        user.Status="suspended";
        await Assert.ThrowsExactlyAsync<ForbiddenException>(()=>Service().CreateAsync(user.AppUserId,new(null),default));
    }

    [TestMethod]
    [TestCategory("UT344-01")]
    public async Task UT344_01_ReviewAsync_DispatcherApproval_PromotesAndRevokesOnce()
    {
        // Chức năng và mục đích: ReviewSupporterRegistration_DispatcherApproval_PromotesAndRevokesOnce; kiểm tra khi đơn pending và Dispatcher hoạt động.
        // Arrange: đơn pending và Dispatcher hoạt động. Act: duyệt rồi duyệt lại. Assert: đổi vai trò, cấp điểm và thu hồi phiên đúng một lần.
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
    [TestCategory("UT344-04")]
    public async Task UT344_04_ReviewAsync_ReinstatementApproval_SkipsInitialGrant()
    {
        // Chức năng và mục đích: ReviewSupporterRegistration_ReinstatementApproval_SkipsInitialGrant; kiểm tra khi đơn reinstatement hợp lệ.
        // Arrange: đơn reinstatement hợp lệ. Act: Dispatcher duyệt và duyệt lại. Assert: khôi phục một lần, không cấp điểm khởi tạo lần nữa.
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
    [TestCategory("UT344-05")]
    public async Task UT344_05_ReviewAsync_AdminAndMissingReason_RejectsInvalidReview()
    {
        // Chức năng và mục đích: ReviewSupporterRegistration_AdminAndMissingReason_RejectsInvalidReview; kiểm tra khi đơn pending, Administrator và Dispatcher.
        // Arrange: đơn pending, Administrator và Dispatcher. Act: thử duyệt sai quyền, thiếu lý do, rồi từ chối hợp lệ. Assert: chỉ Dispatcher với lý do được từ chối đơn; không thu hồi phiên.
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
    [TestCategory("UT342-01")]
    public async Task UT342_01_DetailAsyncListAsync_WrongOwnerAndFilter_RejectsRequest()
    {
        // Chức năng và mục đích: ViewSupporterRegistrationRequests_WrongOwnerAndFilter_RejectsRequest; kiểm tra khi yêu cầu chi tiết không thuộc chủ và bộ lọc sai.
        // Arrange: yêu cầu chi tiết không thuộc chủ và bộ lọc sai. Act: xem chi tiết, lọc danh sách. Assert: không lộ chi tiết; bộ lọc sai bị từ chối.
        var service=Service();var id=Guid.NewGuid();var owner=Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(()=>service.DetailAsync(id,owner,default));
        registrations.Verify(r=>r.DetailAsync(id,owner,It.IsAny<CancellationToken>()),Times.Once);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.ListAsync("unknown",null,1,20,default));
    }
    [TestMethod]
    [TestCategory("UT381-01")]
    public void UT381_01_SupporterRegistrationRepositoryInfo_PendingQuery_TranslatesToSql()
    {
        // Chức năng và mục đích: ViewSupporterRegistrationRequests_PendingQuery_TranslatesToSql; kiểm tra khi truy vấn đơn pending trên Npgsql provider không kết nối DB.
        // Arrange: truy vấn đơn pending trên Npgsql provider không kết nối DB. Act: dịch truy vấn danh sách và chi tiết. Assert: SQL chứa bảng đăng ký, EXISTS và LEFT JOIN.
        using var db=new SOS.DAL.Database.SosDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<SOS.DAL.Database.SosDbContext>().UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused",o=>o.UseNetTopologySuite()).Options);
        var query=new SOS.DAL.Repositories.Implementations.SupporterRegistrationRepository(db).Info().Where(x=>x.Registration.Status=="pending").OrderBy(x=>x.Registration.SubmittedAt).Take(20);
        var sql=query.ToQueryString();StringAssert.Contains(sql,"supporter_registration");StringAssert.Contains(sql,"EXISTS");StringAssert.Contains(sql,"LEFT JOIN");
    }
}
