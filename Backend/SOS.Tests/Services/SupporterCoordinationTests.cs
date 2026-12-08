using SOS.BLL.Policies.Credibility;
using SOS.BLL.DTOs.Rescue;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Models;
using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using System.Linq.Expressions;
namespace SOS.Tests.Services;
[TestClass]
public sealed class SupporterCoordinationTests
{
    [TestMethod]
    [TestCategory("UT378-01")]
    public void UT378_01_SupporterCoordinationRepositoryCandidatesQuery_CandidateAndBusyQueries_TranslateToSql()
    {
        // Chức năng và mục đích: ViewSupporters_CandidateAndBusyQueries_TranslateToSql; kiểm tra khi truy vấn ứng viên trên Npgsql provider không kết nối DB.
        // Arrange: truy vấn ứng viên trên Npgsql provider không kết nối DB. Act: dịch truy vấn. Assert: SQL lọc ứng viên bận bằng NOT EXISTS.
        using var db = new SosDbContext(new DbContextOptionsBuilder<SosDbContext>()
            .UseNpgsql("Host=localhost;Database=coordination_translation;Username=unused", options => options.UseNetTopologySuite()).Options);
        var repository = new SupporterCoordinationRepository(db);
        var query = (IQueryable<AppUser>)typeof(SupporterCoordinationRepository)
            .GetMethod("CandidatesQuery", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(repository, [DateTime.UtcNow.AddMinutes(-6)])!;
        Assert.IsTrue(query.ToQueryString().Contains("NOT EXISTS", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(db.RescueRequests.Where(RescueCoordinationRules.Busy(DateTime.UtcNow))
            .ToQueryString().Contains("additional_rescue_request", StringComparison.OrdinalIgnoreCase));
    }
    private readonly Mock<ISupporterCoordinationRepository> repo = new();
    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<IStaffRepository> staff = new();
    private readonly AppUser supporter = new() { AppUserId=Guid.NewGuid(),FullName="Supporter",Email="test@example.test",Status="active",UserType="Supporter",SupporterStatus="active",CredibilityScore=100,IsAvailableForSupport=true,SupportLocation=new Point(106,10),SupportLocationCapturedAt=DateTime.UtcNow };
    private readonly SosRequest sos = new() { SosRequestId=Guid.NewGuid(),RequesterUserId=Guid.NewGuid(),Status="pending",Location=new Point(106,10),RequesterUser=new AppUser { FullName="Requester" } };
    [TestMethod]
    [TestCategory("UT330-01")]
    public async Task UT330_01_AssignAsyncRespondAsync_LowCredibility_RejectsAssignAndAccept()
    {
        // Chức năng và mục đích: SupporterCoordination_LowCredibility_RejectsAssignAndAccept; kiểm tra khi Supporter có Credibility Score 49.
        // Arrange: Supporter có Credibility Score 49. Act: giao và nhận nhiệm vụ. Assert: cả hai bị từ chối trước khi lưu.
        supporter.CredibilityScore = 49;
        var service = Service(new CredibilityAccessPolicy());
        var request = new AssignSupporterRequest(sos.SosRequestId, supporter.AppUserId, 5);

        await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.AssignAsync(Guid.NewGuid(), request, default));

        var row = Row();
        repo.Setup(r => r.FindAsync(row.RescueRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(row);
        await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            service.RespondAsync(supporter.AppUserId, row.RescueRequestId, true, default));
        repo.Verify(r => r.Add(It.IsAny<RescueRequest>()), Times.Never);
        repo.Verify(r => r.LockSupporterAsync(supporter.AppUserId, It.IsAny<CancellationToken>()), Times.AtLeast(2));
    }
    private RescueRequest? currentRow;
    private SupporterCoordinationService Service(CredibilityAccessPolicy? policy = null,
        INotificationRepository? pushNotifications = null, INotificationPushSender? pushSender = null)
    {
        var work = new Mock<IAuthUnitOfWork>();
        work.Setup(w=>w.ExecuteAsync(It.IsAny<string>(),It.IsAny<Func<CancellationToken,Task<SupportAssignment>>>(),It.IsAny<CancellationToken>())).Returns((string _,Func<CancellationToken,Task<SupportAssignment>> f,CancellationToken ct)=>f(ct));
        work.Setup(w => w.ExecuteAsync(It.IsAny<string>(), It.IsAny<Func<CancellationToken,Task<AcceptRescueResponse>>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, Func<CancellationToken,Task<AcceptRescueResponse>> f, CancellationToken ct) => f(ct));
        var rescues = new Mock<IRescueRepository>();
        rescues.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<RescueRequest,bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<RescueRequest,bool>> predicate, CancellationToken _) => currentRow != null && predicate.Compile()(currentRow) ? currentRow : null);
        var sosRequests = new Mock<ISosRequestRepository>();
        sosRequests.Setup(r => r.GetForUpdateAsync(sos.SosRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(sos);
        sosRequests.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<SosRequest>());
        users.Setup(r => r.GetByIdAsync(It.IsAny<object[]>(), It.IsAny<CancellationToken>())).ReturnsAsync(supporter);
        var notifications = new Mock<INotificationRepository>();
        notifications.Setup(r => r.GetNotificationsByRecipientAsync(supporter.AppUserId, false, It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<NotificationRecipient>());
        var rescueService = new RescueService(rescues.Object, sosRequests.Object, users.Object, notifications.Object, TimeProvider.System, coordination: repo.Object, work: work.Object, credibilityPolicy: policy);
        repo.Setup(r=>r.SosAsync(sos.SosRequestId,It.IsAny<CancellationToken>())).ReturnsAsync(sos);
        users.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<AppUser,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(supporter);
        staff.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(new Staff { Position="Dispatcher",Status="active" });
        return new(repo.Object,new Mock<ISupporterSearchService>().Object,users.Object,staff.Object,work.Object,TimeProvider.System,new Mock<INotificationRealtimePublisher>().Object,Microsoft.Extensions.Logging.Abstractions.NullLogger<SupporterCoordinationService>.Instance, rescueService: rescueService, credibilityPolicy: policy, notifications: pushNotifications, pushSender: pushSender);
    }
    [TestMethod]
    [TestCategory("UT345-01")]
    public async Task UT345_01_SupporterSearchServiceFindAsync_SearchRadiusAndOwner_FiltersAndOrdersNearest()
    {
        // Chức năng và mục đích: ViewSupporters_SearchRadiusAndOwner_FiltersAndOrdersNearest; kiểm tra khi ứng viên gần, xa và chủ SOS.
        // Arrange: ứng viên gần, xa và chủ SOS. Act: tìm theo tọa độ, bán kính và chủ. Assert: loại ngoài bán kính/chủ và xếp gần trước.
        var other = new AppUser { AppUserId=Guid.NewGuid(),FullName="Farther",Email="far@example.test",CredibilityScore=100,SupportLocation=new Point(106.02,10),SupportLocationCapturedAt=DateTime.UtcNow };
        var outside = new AppUser { AppUserId=Guid.NewGuid(),FullName="Outside",SupportLocation=new Point(107,10) };
        repo.Setup(r=>r.CandidatesAsync(It.IsAny<DateTime>(),It.IsAny<CancellationToken>())).ReturnsAsync([other,outside,supporter]);
        var service = new SupporterSearchService(repo.Object,TimeProvider.System);
        var result=await service.FindAsync(10,106,5,null,default);
        Assert.AreEqual(2,result.Count);Assert.AreEqual(supporter.AppUserId,result[0].Supporter.UserId);Assert.IsTrue(result[1].DistanceKm>0);
        Assert.AreEqual(1,(await service.FindAsync(10,106,5,supporter.AppUserId,default)).Count);
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.FindAsync(10,106,double.NaN,null,default));
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.FindAsync(91,106,5,null,default));
    }
    [TestMethod]
    [TestCategory("UT329-01")]
    public async Task UT329_01_AssignAsync_AssignAndRepeat_CreatesPendingOnce()
    {
        // Chức năng và mục đích: SupporterCoordination_AssignAndRepeat_CreatesPendingOnce; kiểm tra khi SOS active, Dispatcher và Supporter hợp lệ.
        // Arrange: SOS active, Dispatcher và Supporter hợp lệ. Act: giao nhiệm vụ hai lần. Assert: lưu một nhiệm vụ pending gắn Dispatcher.
        var service=Service();var actor=Guid.NewGuid();
        var result=await service.AssignAsync(actor,new(sos.SosRequestId,supporter.AppUserId,5),default);
        Assert.AreEqual("pending",result.Status);Assert.IsNull(result.RespondedAt);
        repo.Verify(r=>r.Add(It.Is<RescueRequest>(a=>a.DispatcherStaffId==actor&&a.Status=="pending")),Times.Once);
        var row=Row();repo.Setup(r=>r.ExistingAsync(sos.SosRequestId,supporter.AppUserId,It.IsAny<CancellationToken>())).ReturnsAsync(row);
        Assert.AreEqual(row.RescueRequestId,(await service.AssignAsync(actor,new(sos.SosRequestId,supporter.AppUserId,5),default)).AssignmentId);
        repo.Verify(r=>r.Add(It.IsAny<RescueRequest>()),Times.Once);
    }

    [TestMethod]
    [TestCategory("UT329-02")]
    public async Task UT329_02_AssignAsync_NewAndDuplicateAssignment_PushesOnce()
    {
        // Chức năng và mục đích: SupporterCoordination_NewAndDuplicateAssignment_PushesOnce; kiểm tra khi Supporter có push token active.
        // Arrange: Supporter có push token active. Act: giao nhiệm vụ rồi gửi trùng. Assert: chỉ lời mời mới phát push một lần.
        var pushNotifications = new Mock<INotificationRepository>();
        pushNotifications.Setup(item => item.GetActivePushTokensAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(["registered-token"]);
        var pushSender = new Mock<INotificationPushSender>();
        pushSender.Setup(item => item.SendEmergencyAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<Guid>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<CancellationToken>(),
                It.IsAny<string?>(), It.IsAny<Guid?>()))
            .ReturnsAsync(new PushSendResult(1, 0, null));
        repo.Setup(item => item.Add(It.IsAny<RescueRequest>())).Returns((RescueRequest row) =>
            new Notification
            {
                NotificationId = Guid.CreateVersion7(), NotificationType = "support_assignment",
                Title = "New support request", Content = "A Dispatcher has requested your help.",
                TargetType = "sos_request", TargetId = row.SosRequestId, CreatedAt = row.AssignedAt
            });
        var service = Service(pushNotifications: pushNotifications.Object, pushSender: pushSender.Object);
        var dispatcherId = Guid.CreateVersion7();

        await service.AssignAsync(dispatcherId,
            new AssignSupporterRequest(sos.SosRequestId, supporter.AppUserId, 5), default);
        var existing = Row();
        repo.Setup(item => item.ExistingAsync(sos.SosRequestId, supporter.AppUserId,
            It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        await service.AssignAsync(dispatcherId,
            new AssignSupporterRequest(sos.SosRequestId, supporter.AppUserId, 5), default);

        pushSender.Verify(item => item.SendEmergencyAsync(
            It.Is<IReadOnlyCollection<string>>(tokens => tokens.Contains("registered-token")),
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            "Dispatcher", It.IsAny<DateTime>(), "support_assignment", It.IsAny<CancellationToken>(),
            "sos_request", sos.SosRequestId), Times.Once);
    }
    [TestMethod]
    [TestCategory("UT329-03")]
    public async Task UT329_03_AssignAsync_ProbationRecovery_AllowsAssignment()
    {
        // Chức năng và mục đích: SupporterCoordination_ProbationRecovery_AllowsAssignment; kiểm tra khi Supporter probation chưa bật ready mode.
        // Arrange: Supporter probation chưa bật ready mode. Act: Dispatcher giao nhiệm vụ phục hồi. Assert: lưu nhiệm vụ RECOVERY_MISSION pending.
        supporter.SupporterStatus = "probation";
        supporter.IsAvailableForSupport = false;
        var service = Service(new CredibilityAccessPolicy());

        var result = await service.AssignAsync(
            Guid.NewGuid(), new(sos.SosRequestId, supporter.AppUserId, 5), default);

        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual("RECOVERY_MISSION", result.RequestType);
        repo.Verify(r => r.Add(It.Is<RescueRequest>(row =>
            row.SupporterUserId == supporter.AppUserId && row.DispatcherStaffId != null)), Times.Once);
    }
    [TestMethod]
    [TestCategory("UT329-04")]
    public async Task UT329_04_AssignAsync_StaleUnavailableOrBusy_RejectsAssignment()
    {
        // Chức năng và mục đích: SupporterCoordination_StaleUnavailableOrBusy_RejectsAssignment; kiểm tra khi vị trí cũ, tắt sẵn sàng hoặc bận.
        // Arrange: vị trí cũ, tắt sẵn sàng hoặc bận. Act: thử giao nhiệm vụ từng trạng thái. Assert: không tạo nhiệm vụ.
        var service=Service();var request=new AssignSupporterRequest(sos.SosRequestId,supporter.AppUserId,5);
        supporter.SupportLocationCapturedAt=DateTime.UtcNow.AddMinutes(-7);
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.AssignAsync(Guid.NewGuid(),request,default));
        supporter.SupportLocationCapturedAt=DateTime.UtcNow;supporter.IsAvailableForSupport=false;
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.AssignAsync(Guid.NewGuid(),request,default));
        supporter.IsAvailableForSupport=true;repo.Setup(r=>r.BusyAsync(supporter.AppUserId,null,It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.AssignAsync(Guid.NewGuid(),request,default));
        repo.Verify(r=>r.Add(It.IsAny<RescueRequest>()),Times.Never);
    }
    [TestMethod]
    [TestCategory("UT329-05")]
    public async Task UT329_05_AssignAsync_PendingThenReleased_BlocksThenAllows()
    {
        // Chức năng và mục đích: SupporterCoordination_PendingThenReleased_BlocksThenAllows; kiểm tra khi có nhiệm vụ pending rồi được giải phóng.
        // Arrange: có nhiệm vụ pending rồi được giải phóng. Act: thử giao hai lần. Assert: chặn khi bận; cho phép sau giải phóng.
        var service = Service();
        repo.Setup(r => r.BusyAsync(supporter.AppUserId, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.AssignAsync(Guid.NewGuid(), new(sos.SosRequestId, supporter.AppUserId, 5), default));
        repo.Verify(r => r.Add(It.IsAny<RescueRequest>()), Times.Never);
        // The existing terminal/closed assignment is no longer considered busy by persistence.
        repo.Setup(r => r.BusyAsync(supporter.AppUserId, null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Assert.AreEqual("pending", (await service.AssignAsync(Guid.NewGuid(), new(sos.SosRequestId, supporter.AppUserId, 5), default)).Status);
    }

    [TestMethod]
    [TestCategory("UT331-01")]
    public async Task UT331_01_RespondAsync_ReservedOtherSos_RejectsAcceptAllowsDecline()
    {
        // Chức năng và mục đích: SupporterCoordination_ReservedOtherSos_RejectsAcceptAllowsDecline; kiểm tra khi Supporter được giữ chỗ cho SOS khác.
        // Arrange: Supporter được giữ chỗ cho SOS khác. Act: nhận rồi từ chối lời mời. Assert: không được nhận; được từ chối.
        var service = Service(); var row = Row();
        repo.Setup(r => r.FindAsync(row.RescueRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(row);
        repo.Setup(r => r.BusyAsync(supporter.AppUserId, sos.SosRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.RespondAsync(supporter.AppUserId, row.RescueRequestId, true, default));
        Assert.AreEqual("pending", row.Status);
        Assert.AreEqual("declined", (await service.RespondAsync(supporter.AppUserId, row.RescueRequestId, false, default)).Status);
    }

    private RescueRequest Row() => currentRow = new() { RescueRequestId=Guid.NewGuid(),SosRequestId=sos.SosRequestId,SupporterUserId=supporter.AppUserId,DispatcherStaffId=Guid.NewGuid(),Status="pending",AssignedAt=DateTime.UtcNow,SosRequest=sos,SupporterUser=supporter };
    [TestMethod]
    [TestCategory("UT331-02")]
    public async Task UT331_02_RespondAsync_OwnerAndRepeatedResponse_EnforcesTerminalState()
    {
        // Chức năng và mục đích: SupporterCoordination_OwnerAndRepeatedResponse_EnforcesTerminalState; kiểm tra khi lời mời pending thuộc Supporter.
        // Arrange: lời mời pending thuộc Supporter. Act: người lạ nhận, chủ nhận lại và đổi ý. Assert: chỉ chủ nhận; lặp không đổi thời điểm; đổi ý bị chặn.
        var service=Service();var row=Row();repo.Setup(r=>r.FindAsync(row.RescueRequestId,It.IsAny<CancellationToken>())).ReturnsAsync(row);
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(()=>service.RespondAsync(Guid.NewGuid(),row.RescueRequestId,true,default));
        Assert.AreEqual("accepted",(await service.RespondAsync(supporter.AppUserId,row.RescueRequestId,true,default)).Status);Assert.AreEqual("active",sos.Status);
        var time=row.RespondedAt;await service.RespondAsync(supporter.AppUserId,row.RescueRequestId,true,default);Assert.AreEqual(time,row.RespondedAt);
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.RespondAsync(supporter.AppUserId,row.RescueRequestId,false,default));
    }
    [TestMethod]
    [TestCategory("UT331-03")]
    public async Task UT331_03_RespondAsync_DeclineAndClosedSos_PreservesSosState()
    {
        // Chức năng và mục đích: SupporterCoordination_DeclineAndClosedSos_PreservesSosState; kiểm tra khi lời mời pending và SOS đóng sau đó.
        // Arrange: lời mời pending và SOS đóng sau đó. Act: từ chối rồi thử nhận. Assert: SOS không active; không nhận SOS đã đóng.
        var service=Service();var row=Row();repo.Setup(r=>r.FindAsync(row.RescueRequestId,It.IsAny<CancellationToken>())).ReturnsAsync(row);
        Assert.AreEqual("declined",(await service.RespondAsync(supporter.AppUserId,row.RescueRequestId,false,default)).Status);Assert.AreEqual("pending",sos.Status);
        row.Status="pending";sos.Status="resolved";
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.RespondAsync(supporter.AppUserId,row.RescueRequestId,true,default));
    }
}
