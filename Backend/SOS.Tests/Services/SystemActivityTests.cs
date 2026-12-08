using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.Tests.Services;
[TestClass]
public sealed class SystemActivityTests
{
    private static SosDbContext Context() => new(new DbContextOptionsBuilder<SosDbContext>().UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused",o=>o.UseNetTopologySuite()).Options);
    private static ActivityLogInterceptor Interceptor(Guid owner, Guid request) {
        var actor=new Mock<IActivityContextAccessor>();actor.SetupGet(a=>a.Current).Returns(new ActivityContext(owner,null,request));return new(actor.Object);
    }
    [TestMethod]
    [TestCategory("UT353-03")]
    public void UT353_03_Capture_NewSosGetsOneAuditAndNoMessagesCoordinatesOrCredentialsAreCopied_NewSosGetsOneAuditAndNoMessagesCoordinatesOrCredentialsAreCopied()
    {
        using var db=Context();var owner=Guid.NewGuid();var request=Guid.NewGuid();var id=Guid.NewGuid();
        db.SosRequests.Add(new SosRequest { SosRequestId=id,RequesterUserId=owner,Status="pending",MessageSnapshot="PRIVATE SOS",SettingsSnapshot="PRIVATE SETTINGS" });
        var interceptor=Interceptor(owner,request);interceptor.Capture(db);interceptor.Capture(db);
        var log=db.SystemActivityLogs.Local.Single();Assert.AreEqual("SOS_CREATED",log.ActionCode);Assert.AreEqual(id,log.EntityId);Assert.AreEqual(owner,log.ActorAppUserId);Assert.AreEqual(request,log.RequestId);
        Assert.IsFalse(log.Metadata!.Contains("PRIVATE"));Assert.IsNull(log.IpAddress);
        Assert.AreEqual(EntityState.Added,db.Entry(log).State);
        interceptor.Discard(db);Assert.AreEqual(0,db.SystemActivityLogs.Local.Count);
    }
    [TestMethod]
    [TestCategory("UT353-04")]
    public void UT353_04_Capture_RetryOfUnchangedSosDoesNotCreateAnotherCreationEvent_RetryOfUnchangedSosDoesNotCreateAnotherCreationEvent()
    {
        using var db=Context();db.Attach(new SosRequest { SosRequestId=Guid.NewGuid(),Status="pending" });
        Interceptor(Guid.NewGuid(),Guid.NewGuid()).Capture(db);Assert.AreEqual(0,db.SystemActivityLogs.Local.Count);
    }
    [TestMethod]
    [TestCategory("UT353-01")]
    public void UT353_01_Capture_AllTargetCreatesAndAssignmentResponseChangesAreCaptured_AllTargetCreatesAndAssignmentResponseChangesAreCaptured()
    {
        using var db=Context();db.Checkpoints.Add(new Checkpoint { CheckpointId=Guid.NewGuid(),Status="pending" });db.DangerousRoutes.Add(new DangerousRoute { RouteId=Guid.NewGuid(),Status="pending" });db.DangerZones.Add(new DangerZone { ZoneId=Guid.NewGuid(),Status="approved" });db.Comments.Add(new Comment { CommentId=Guid.NewGuid(),Status="published",Content="PRIVATE COMMENT" });db.RescueRequests.Add(new RescueRequest { RescueRequestId=Guid.NewGuid(),DispatcherStaffId=Guid.NewGuid(),Status="pending" });
        var existing=new RescueRequest { RescueRequestId=Guid.NewGuid(),Status="pending" };db.Attach(existing);existing.Status="declined";
        Interceptor(Guid.NewGuid(),Guid.NewGuid()).Capture(db);
        var codes=db.SystemActivityLogs.Local.Select(l=>l.ActionCode).ToArray();CollectionAssert.AreEquivalent(new[]{"CHECKPOINT_CREATED","ROUTE_CREATED","ZONE_CREATED","COMMENT_CREATED","SUPPORT_ASSIGNMENT_REQUESTED","RESCUE_DECLINED"},codes);
        Assert.IsTrue(db.SystemActivityLogs.Local.All(l=>!l.Metadata!.Contains("PRIVATE COMMENT")));
    }
    [TestMethod]
    [TestCategory("UT353-02")]
    public void UT353_02_Capture_ExistingDomainDeletionHistoryIsPreservedAndCorrelatedWithoutDuplicate_ExistingDomainDeletionHistoryIsPreservedAndCorrelatedWithoutDuplicate()
    {
        using var db=Context();var comment=new Comment { CommentId=Guid.NewGuid(),Status="published" };db.Attach(comment);comment.Status="deleted";
        var log=new SystemActivityLog { ActivityLogId=Guid.NewGuid(),EntityType="comment",EntityId=comment.CommentId,ActionCode="COMMENT_DELETE_OWN",Result="success" };db.SystemActivityLogs.Add(log);
        var request=Guid.NewGuid();Interceptor(Guid.NewGuid(),request).Capture(db);Assert.AreEqual(1,db.SystemActivityLogs.Local.Count);Assert.AreEqual(request,log.RequestId);Assert.AreEqual("COMMENT_DELETE_OWN",log.ActionCode);
    }
    [TestMethod]
    // Dịch vụ phải xác thực bộ lọc và loại metadata nhạy cảm khỏi dữ liệu trả về.
    [TestCategory("UT347-01")]
    public async Task UT347_01_ListAsync_RawMetadata_ExcludesSensitiveContent()
    {
        // Mục đích: danh sách nhật ký trả thông tin cần thiết nhưng không lộ metadata nhạy cảm.
        // Arrange: repository trả một log có chuỗi riêng tư trong metadata.
        var repository=new Mock<ISystemLogRepository>();
        repository.Setup(r=>r.ListAsync(It.IsAny<DateTime>(),It.IsAny<DateTime>(),null,null,"",1,20,It.IsAny<CancellationToken>())).ReturnsAsync((new SystemActivityLog[]{new() {ActivityLogId=Guid.NewGuid(),ActionCode="COMMENT_CREATED",EntityType="comment",Result="success",Metadata="PRIVATE TOKEN RAW CONTENT",CreatedAt=DateTime.UtcNow}},1));
        // Act: đọc danh sách nhật ký.
        var service=new SystemLogService(repository.Object,TimeProvider.System);var data=await service.ListAsync(null,null,null,null,null,1,20,default);var json=JsonSerializer.Serialize(data);
        // Assert: dữ liệu riêng tư và trường metadata không xuất hiện.
        Assert.IsFalse(json.Contains("PRIVATE"));Assert.IsFalse(json.Contains("Metadata"));
    }

    // Bộ lọc kết quả không thuộc tập cho phép phải bị từ chối trước khi truy vấn.
    [TestMethod]
    [TestCategory("UT347-02")]
    public async Task UT347_02_ListAsync_UnknownResultFilter_RejectsRequest()
    {
        // Mục đích: bộ lọc kết quả ngoài tập cho phép phải bị từ chối.
        // Arrange: dịch vụ có repository giả và result=unknown.
        var service=new SystemLogService(new Mock<ISystemLogRepository>().Object,TimeProvider.System);
        // Act và Assert: từ chối trước khi truy vấn.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.ListAsync(null,null,null,"unknown",null,1,20,default));
    }

    // Khoảng thời gian vượt giới hạn phải bị từ chối trước khi truy vấn.
    [TestMethod]
    [TestCategory("UT347-03")]
    public async Task UT347_03_ListAsync_ExcessiveDateRange_RejectsRequest()
    {
        // Mục đích: khoảng thời gian vượt 366 ngày phải bị từ chối.
        // Arrange: chọn ngày bắt đầu cách hiện tại hai năm.
        var service=new SystemLogService(new Mock<ISystemLogRepository>().Object,TimeProvider.System);
        // Act và Assert: từ chối khoảng ngày sai.
        await Assert.ThrowsExactlyAsync<RequestValidationException>(()=>service.ListAsync(DateTimeOffset.UtcNow.AddYears(-2),DateTimeOffset.UtcNow,null,null,null,1,20,default));
    }
}
