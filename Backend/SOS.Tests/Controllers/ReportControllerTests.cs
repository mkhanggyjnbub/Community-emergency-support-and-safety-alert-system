using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class ReportControllerTests
{
    [TestMethod]
    [DataRow(nameof(ReportController.Get), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.GetSubjects), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.GetSubjectReports), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.GetCommentReports), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.ReviewCommentReport), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.Create), "Customer,Supporter")]
    [DataRow(nameof(ReportController.GetById), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.GetParticipantProfile), "Administrator,Dispatcher,MapModerator")]
    [DataRow(nameof(ReportController.UpdateStatus), "Administrator,Dispatcher,MapModerator")]
    public void Endpoints_RestrictRoles(string method, string roles)
    {
        var attribute = typeof(ReportController).GetMethod(method)!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.IsNotNull(attribute);
        Assert.AreEqual(roles, attribute.Roles);
    }

    [TestMethod]
    public async Task Create_UsesAuthenticatedReporterAndReturns201()
    {
        var id = Guid.NewGuid();
        var request = new CreateReportRequest("checkpoint", Guid.NewGuid(), "Reason") { BehaviorId = Guid.NewGuid() };
        var service = new Mock<IReportService>();
        service.Setup(s => s.CreateAsync(id, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreatedReportResponse(Guid.NewGuid(), request.TargetType, request.TargetId, "pending", DateTime.UtcNow));
        var controller = Controller(service, id.ToString(), "USER");
        var result = await controller.Create(request, default) as ObjectResult;
        Assert.AreEqual(201, result?.StatusCode);
        service.Verify(s => s.CreateAsync(id, request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow("STAFF", "valid")]
    [DataRow("USER", "invalid")]
    [DataRow("USER", "empty")]
    public async Task Create_InvalidIdentityNeverCallsService(string type, string subject)
    {
        var id = subject == "valid" ? Guid.NewGuid().ToString() : subject == "empty" ? Guid.Empty.ToString() : "invalid";
        var service = new Mock<IReportService>();
        var result = await Controller(service, id, type).Create(new("checkpoint", Guid.NewGuid(), "Reason"), default);
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(result);
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task List_RequiresStaffIdentityEvenWithRoleClaim()
    {
        var service = new Mock<IReportService>();
        var result = await Controller(service, Guid.NewGuid().ToString(), "USER").Get(new(), default);
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(result);
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task DetailAndUpdate_RequireStaffIdentity()
    {
        var service = new Mock<IReportService>();
        var controller = Controller(service, Guid.NewGuid().ToString(), "USER");
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(await controller.GetById(Guid.NewGuid(), default));
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(await controller.UpdateStatus(Guid.NewGuid(),
            new("reviewing", "pending"), default));
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    public async Task Update_TakesReviewerFromClaimsAndReturns200()
    {
        var reviewer = Guid.NewGuid(); var report = Guid.NewGuid();
        var request = new UpdateReportStatusRequest("reviewing", "pending");
        var service = new Mock<IReportService>();
        service.Setup(s => s.UpdateStatusAsync(report, reviewer, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpdatedReportStatusResponse(report, "reviewing", reviewer, null, DateTime.UtcNow));
        var result = await Controller(service, reviewer.ToString(), "STAFF").UpdateStatus(report, request, default) as ObjectResult;
        Assert.AreEqual(200, result?.StatusCode);
        service.Verify(s => s.UpdateStatusAsync(report, reviewer, request, It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow(400)]
    [DataRow(404)]
    [DataRow(409)]
    public async Task Update_MapsWorkflowErrors(int expected)
    {
        Exception error = expected switch {
            400 => new ArgumentException("Invalid status"),
            404 => new KeyNotFoundException("Missing report"),
            _ => new SOS.BLL.Exceptions.ConflictException("Updated by another reviewer")
        };
        var service = new Mock<IReportService>();
        service.Setup(s => s.UpdateStatusAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<UpdateReportStatusRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(error);
        var result = await Controller(service, Guid.NewGuid().ToString(), "STAFF")
            .UpdateStatus(Guid.NewGuid(), new("reviewing", "pending"), default) as ObjectResult;
        Assert.AreEqual(expected, result?.StatusCode);
    }

    [TestMethod]
    [DataRow(400)]
    [DataRow(403)]
    [DataRow(404)]
    [DataRow(409)]
    public async Task Create_MapsExpectedErrors(int expected)
    {
        Exception error = expected switch {
            400 => new ArgumentException("Invalid target"),
            403 => new UnauthorizedAccessException("Account disabled"),
            404 => new KeyNotFoundException("Unavailable"),
            _ => new InvalidOperationException("Duplicate")
        };
        var service = new Mock<IReportService>();
        service.Setup(s => s.CreateAsync(It.IsAny<Guid>(), It.IsAny<CreateReportRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(error);
        var result = await Controller(service, Guid.NewGuid().ToString(), "USER")
            .Create(new("checkpoint", Guid.NewGuid(), "Reason") { BehaviorId = Guid.NewGuid() }, default) as ObjectResult;
        Assert.AreEqual(expected, result?.StatusCode);
    }

    [TestMethod]
    public async Task Create_RequiresBehaviorBeforeCallingService()
    {
        var service = new Mock<IReportService>();
        var controller = Controller(service, Guid.NewGuid().ToString(), "USER");
        Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.Create(new("checkpoint", Guid.NewGuid(), "Reason"), default));
        service.VerifyNoOtherCalls();
    }

    private static ReportController Controller(Mock<IReportService> service, string id, string type) => new(service.Object)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
                new Claim(ClaimTypes.NameIdentifier, id), new Claim(AuthConstants.LoginTypeClaim, type),
                new Claim(ClaimTypes.Role, "Administrator")
            }, "test"))
        }}
    };
}
