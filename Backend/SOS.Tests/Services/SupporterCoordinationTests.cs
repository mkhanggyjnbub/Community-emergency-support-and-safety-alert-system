using Moq;
using NetTopologySuite.Geometries;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using System.Linq.Expressions;
using SOS.BLL.Policies.Credibility;
namespace SOS.Tests.Services;
[TestClass]
public sealed class SupporterCoordinationTests
{
    private readonly Mock<ISupporterCoordinationRepository> repo = new();
    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<IStaffRepository> staff = new();
    private readonly AppUser supporter = new() { AppUserId=Guid.NewGuid(),FullName="Supporter",Email="test@example.test",Status="active",UserType="Supporter",SupporterStatus="active",CredibilityScore=100,IsAvailableForSupport=true,SupportLocation=new Point(106,10),SupportLocationCapturedAt=DateTime.UtcNow };
    private readonly SosRequest sos = new() { SosRequestId=Guid.NewGuid(),RequesterUserId=Guid.NewGuid(),Status="pending",Location=new Point(106,10),RequesterUser=new AppUser { FullName="Requester" } };
    private SupporterCoordinationService Service(CredibilityAccessPolicy? policy = null)
    {
        var work = new Mock<IAuthUnitOfWork>();
        work.Setup(w=>w.ExecuteAsync(It.IsAny<string>(),It.IsAny<Func<CancellationToken,Task<SupportAssignment>>>(),It.IsAny<CancellationToken>())).Returns((string _,Func<CancellationToken,Task<SupportAssignment>> f,CancellationToken ct)=>f(ct));
        repo.Setup(r=>r.SosAsync(sos.SosRequestId,It.IsAny<CancellationToken>())).ReturnsAsync(sos);
        users.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<AppUser,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(supporter);
        staff.Setup(r=>r.FirstOrDefaultAsync(It.IsAny<Expression<Func<Staff,bool>>>(),It.IsAny<CancellationToken>())).ReturnsAsync(new Staff { Position="Dispatcher",Status="active" });
        return new(repo.Object,new Mock<ISupporterSearchService>().Object,users.Object,staff.Object,work.Object,TimeProvider.System,new Mock<INotificationRealtimePublisher>().Object,Microsoft.Extensions.Logging.Abstractions.NullLogger<SupporterCoordinationService>.Instance, credibilityPolicy: policy);
    }
    [TestMethod]
    public async Task SearchFiltersRadiusExcludesOwnerAndOrdersNearestFirst()
    {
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
    public async Task AssignCreatesPendingWithDispatcherAndDuplicateIsIdempotent()
    {
        var service=Service();var actor=Guid.NewGuid();
        var result=await service.AssignAsync(actor,new(sos.SosRequestId,supporter.AppUserId,5),default);
        Assert.AreEqual("pending",result.Status);Assert.IsNull(result.RespondedAt);
        repo.Verify(r=>r.Add(It.Is<RescueRequest>(a=>a.DispatcherStaffId==actor&&a.Status=="pending")),Times.Once);
        var row=Row();repo.Setup(r=>r.ExistingAsync(sos.SosRequestId,supporter.AppUserId,It.IsAny<CancellationToken>())).ReturnsAsync(row);
        Assert.AreEqual(row.RescueRequestId,(await service.AssignAsync(actor,new(sos.SosRequestId,supporter.AppUserId,5),default)).AssignmentId);
        repo.Verify(r=>r.Add(It.IsAny<RescueRequest>()),Times.Once);
    }
    [TestMethod]
    public async Task AssignRejectsStaleUnavailableAndBusyCandidates()
    {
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
    public async Task AssignAndAccept_WhenCredibilityIsBelowFifty_AreRejectedBeforeWrite()
    {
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
    [TestMethod]
    public async Task PendingAssignmentBlocksAnotherAssignmentUntilReleased()
    {
        var service = Service();
        repo.Setup(r => r.BusyAsync(supporter.AppUserId, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.AssignAsync(Guid.NewGuid(), new(sos.SosRequestId, supporter.AppUserId, 5), default));
        repo.Verify(r => r.Add(It.IsAny<RescueRequest>()), Times.Never);
        // The existing terminal/closed assignment is no longer considered busy by persistence.
        repo.Setup(r => r.BusyAsync(supporter.AppUserId, null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Assert.AreEqual("pending", (await service.AssignAsync(Guid.NewGuid(), new(sos.SosRequestId, supporter.AppUserId, 5), default)).Status);
    }

    [TestMethod]
    public async Task CannotAcceptWhenAnotherSosIsReservedButCanDecline()
    {
        var service = Service(); var row = Row();
        repo.Setup(r => r.FindAsync(row.RescueRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(row);
        repo.Setup(r => r.BusyAsync(supporter.AppUserId, sos.SosRequestId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.RespondAsync(supporter.AppUserId, row.RescueRequestId, true, default));
        Assert.AreEqual("pending", row.Status);
        Assert.AreEqual("declined", (await service.RespondAsync(supporter.AppUserId, row.RescueRequestId, false, default)).Status);
    }

    private RescueRequest Row() => new() { RescueRequestId=Guid.NewGuid(),SosRequestId=sos.SosRequestId,SupporterUserId=supporter.AppUserId,DispatcherStaffId=Guid.NewGuid(),Status="pending",AssignedAt=DateTime.UtcNow,SosRequest=sos,SupporterUser=supporter };
    [TestMethod]
    public async Task ResponsesAreOwnerScopedTerminalAndIdempotent()
    {
        var service=Service();var row=Row();repo.Setup(r=>r.FindAsync(row.RescueRequestId,It.IsAny<CancellationToken>())).ReturnsAsync(row);
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(()=>service.RespondAsync(Guid.NewGuid(),row.RescueRequestId,true,default));
        Assert.AreEqual("accepted",(await service.RespondAsync(supporter.AppUserId,row.RescueRequestId,true,default)).Status);Assert.AreEqual("active",sos.Status);
        var time=row.RespondedAt;await service.RespondAsync(supporter.AppUserId,row.RescueRequestId,true,default);Assert.AreEqual(time,row.RespondedAt);
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.RespondAsync(supporter.AppUserId,row.RescueRequestId,false,default));
    }
    [TestMethod]
    public async Task DeclineDoesNotActivateSosAndClosedSosCannotBeAccepted()
    {
        var service=Service();var row=Row();repo.Setup(r=>r.FindAsync(row.RescueRequestId,It.IsAny<CancellationToken>())).ReturnsAsync(row);
        Assert.AreEqual("declined",(await service.RespondAsync(supporter.AppUserId,row.RescueRequestId,false,default)).Status);Assert.AreEqual("pending",sos.Status);
        row.Status="pending";sos.Status="resolved";
        await Assert.ThrowsExactlyAsync<ConflictException>(()=>service.RespondAsync(supporter.AppUserId,row.RescueRequestId,true,default));
    }
}
