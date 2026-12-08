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
    [TestCategory("UT173-01")]
    public async Task UT173_01_Create_AuthenticatedCaller_ReturnsCreated()
    {
        // Arrange: Chuẩn bị người dùng gửi báo cáo đúng định dạng.
        // Act: Gọi Create với dữ liệu của từng trường hợp.
        // Assert: Xác minh gọi dịch vụ với mã người báo cáo từ phiên và trả 201.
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
    [DataRow("STAFF", "valid", DisplayName = "UT173_02_Create_InvalidIdentity_RejectsBeforeService")]
    [DataRow("USER", "invalid", DisplayName = "UT173_03_Create_InvalidIdentity_RejectsBeforeService")]
    [DataRow("USER", "empty", DisplayName = "UT173_04_Create_InvalidIdentity_RejectsBeforeService")]
    public async Task Create_InvalidIdentityNeverCallsService(string type, string subject)
    {
        // Arrange: Chuẩn bị phiên nhân viên hoặc mã người dùng không hợp lệ.
        // Act: Gọi Create với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối trước khi gọi dịch vụ.
        var id = subject == "valid" ? Guid.NewGuid().ToString() : subject == "empty" ? Guid.Empty.ToString() : "invalid";
        var service = new Mock<IReportService>();
        var result = await Controller(service, id, type).Create(new("checkpoint", Guid.NewGuid(), "Reason"), default);
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(result);
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT174-01")]
    public async Task UT174_01_Get_UserSessionWithStaffRole_RejectsRequest()
    {
        // Arrange: Chuẩn bị phiên USER có claim vai trò nhân viên.
        // Act: Gọi Get với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối truy vấn báo cáo.
        var service = new Mock<IReportService>();
        var result = await Controller(service, Guid.NewGuid().ToString(), "USER").Get(new(), default);
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(result);
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT175-01")]
    public async Task UT175_01_GetById_UserSession_RejectsBothActions()
    {
        // Arrange: Chuẩn bị phiên USER yêu cầu xem chi tiết và cập nhật.
        // Act: Gọi GetById / UpdateStatus với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối cả hai thao tác.
        var service = new Mock<IReportService>();
        var controller = Controller(service, Guid.NewGuid().ToString(), "USER");
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(await controller.GetById(Guid.NewGuid(), default));
        Assert.IsInstanceOfType<UnauthorizedObjectResult>(await controller.UpdateStatus(Guid.NewGuid(),
            new("reviewing", "pending"), default));
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [TestCategory("UT176-01")]
    public async Task UT176_01_UpdateStatus_StaffClaim_ReturnsUpdatedStatus()
    {
        // Arrange: Chuẩn bị nhân viên cập nhật trạng thái báo cáo.
        // Act: Gọi UpdateStatus với dữ liệu của từng trường hợp.
        // Assert: Xác minh dùng mã người xem xét từ phiên và trả 200.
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
    [DataRow(400, DisplayName = "UT176_02_UpdateStatus_WorkflowError_MapsHttpStatus")]
    [DataRow(404, DisplayName = "UT176_03_UpdateStatus_WorkflowError_MapsHttpStatus")]
    [DataRow(409, DisplayName = "UT176_04_UpdateStatus_WorkflowError_MapsHttpStatus")]
    public async Task Update_MapsWorkflowErrors(int expected)
    {
        // Arrange: Chuẩn bị dịch vụ cập nhật trả lỗi theo từng trường hợp.
        // Act: Gọi UpdateStatus với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng mã 400, 404 hoặc 409.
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
    [DataRow(400, DisplayName = "UT173_05_Create_ServiceError_MapsHttpStatus")]
    [DataRow(403, DisplayName = "UT173_06_Create_ServiceError_MapsHttpStatus")]
    [DataRow(404, DisplayName = "UT173_07_Create_ServiceError_MapsHttpStatus")]
    [DataRow(409, DisplayName = "UT173_08_Create_ServiceError_MapsHttpStatus")]
    public async Task Create_MapsExpectedErrors(int expected)
    {
        // Arrange: Chuẩn bị dịch vụ tạo trả lỗi nghiệp vụ.
        // Act: Gọi Create với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng mã HTTP tương ứng.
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
    [TestCategory("UT173-09")]
    public async Task UT173_09_Create_MissingBehavior_ReturnsBadRequest()
    {
        // Arrange: Chuẩn bị báo cáo thiếu loại hành vi.
        // Act: Gọi Create với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả lỗi dữ liệu trước khi gọi dịch vụ.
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
