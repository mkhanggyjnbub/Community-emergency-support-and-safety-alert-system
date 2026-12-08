using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.SafetyCircles;
using SOS.BLL.Services.Interfaces;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class SafetyCircleLiveLocationControllerTests
{
    private static readonly DateTimeOffset CapturedAt = new(2026, 11, 26, 2, 0, 0, TimeSpan.Zero);
    private static readonly StartLiveLocationRequest StartRequest = new("15m", 10.77, 106.69, 4, CapturedAt);
    private static readonly UpdateLiveLocationRequest UpdateRequest = new(10.77, 106.69, 4, CapturedAt);

    [TestMethod]
    [DataRow(null, DisplayName = "UT178_01_GetCurrent_InvalidSubject_RejectsAllEndpoints")]
    [DataRow("invalid-subject", DisplayName = "UT178_02_GetCurrent_InvalidSubject_RejectsAllEndpoints")]
    [DataRow("00000000-0000-0000-0000-000000000000", DisplayName = "UT178_03_GetCurrent_InvalidSubject_RejectsAllEndpoints")]
    public async Task MissingOrInvalidSubjectCannotAccessOrChangeSharing(string? subject)
    {
        // Arrange: Chuẩn bị định danh bị thiếu, sai hoặc rỗng.
        // Act: Gọi GetCurrent / GetMyStatus / Start / Update / Stop / UpdateConsent với dữ liệu của từng trường hợp.
        // Assert: Xác minh từ chối tất cả thao tác mà không gọi dịch vụ.
        var service = new Mock<ILiveLocationService>(MockBehavior.Strict);
        var endpoint = CreateController(service.Object, subject);

        Assert.IsInstanceOfType<UnauthorizedResult>(await endpoint.GetCurrent(Guid.NewGuid(), default));
        Assert.IsInstanceOfType<UnauthorizedResult>(await endpoint.GetMyStatus());
        Assert.IsInstanceOfType<UnauthorizedResult>(await endpoint.Start(StartRequest, default));
        Assert.IsInstanceOfType<UnauthorizedResult>(await endpoint.Update(UpdateRequest, default));
        Assert.IsInstanceOfType<UnauthorizedResult>(await endpoint.Stop(default));
        Assert.IsInstanceOfType<UnauthorizedResult>(
            await endpoint.UpdateConsent(Guid.NewGuid(), new UpdateLocationConsentRequest(true), default));
        service.VerifyNoOtherCalls();
    }

    [TestMethod]
    [DataRow(ClaimTypes.NameIdentifier, DisplayName = "UT179_01_GetCurrent_ValidSubject_UsesActorForReadAndStop")]
    [DataRow("sub", DisplayName = "UT179_02_GetCurrent_ValidSubject_UsesActorForReadAndStop")]
    public async Task GetAndStopUseTheAuthenticatedActor(string claimType)
    {
        // Arrange: Chuẩn bị phiên có claim định danh hợp lệ.
        // Act: Gọi GetCurrent / GetMyStatus / Stop với dữ liệu của từng trường hợp.
        // Assert: Xác minh dùng đúng người dùng khi đọc và dừng chia sẻ.
        var userId = Guid.NewGuid();
        var circleId = Guid.NewGuid();
        using var source = new CancellationTokenSource();
        var service = new Mock<ILiveLocationService>(MockBehavior.Strict);
        var response = new MyLiveLocationStatusResponse(false, null, null, null);
        service.Setup(s => s.GetCurrentAsync(userId, circleId, source.Token))
            .ReturnsAsync(Array.Empty<LiveLocationResponse>());
        service.Setup(s => s.GetStatusAsync(userId)).ReturnsAsync(response);
        service.Setup(s => s.StopAsync(userId, source.Token)).Returns(Task.CompletedTask);
        var endpoint = CreateController(service.Object, userId.ToString(), claimType);

        var locations = (OkObjectResult)await endpoint.GetCurrent(circleId, source.Token);
        Assert.AreEqual(0, ((IReadOnlyList<LiveLocationResponse>)locations.Value!).Count);
        var status = (OkObjectResult)await endpoint.GetMyStatus();
        Assert.AreSame(response, status.Value);
        Assert.IsInstanceOfType<NoContentResult>(await endpoint.Stop(source.Token));
        service.Verify(s => s.StopAsync(userId, source.Token), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT180-01")]
    public async Task UT180_01_Start_ValidBody_ReturnsServiceResult()
    {
        // Arrange: Chuẩn bị yêu cầu bắt đầu, cập nhật và xác nhận đồng ý hợp lệ.
        // Act: Gọi Start / Update / UpdateConsent với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng kết quả của dịch vụ theo phiên đăng nhập.
        var userId = Guid.NewGuid();
        var circleId = Guid.NewGuid();
        using var source = new CancellationTokenSource();
        var location = new LiveLocationResponse(circleId, userId, "Fixture owner", null,
            10.77, 106.69, 4, CapturedAt, CapturedAt.AddMinutes(15), CapturedAt.AddSeconds(30), true);
        var consent = new LocationConsentResponse(circleId, false);
        var service = new Mock<ILiveLocationService>(MockBehavior.Strict);
        service.Setup(s => s.StartAsync(userId, StartRequest, source.Token)).ReturnsAsync(location);
        service.Setup(s => s.UpdateAsync(userId, UpdateRequest, source.Token)).ReturnsAsync(location);
        service.Setup(s => s.UpdateConsentAsync(userId, circleId, false, source.Token)).ReturnsAsync(consent);
        var endpoint = CreateController(service.Object, userId.ToString());

        Assert.AreSame(location, ((OkObjectResult)await endpoint.Start(StartRequest, source.Token)).Value);
        Assert.AreSame(location, ((OkObjectResult)await endpoint.Update(UpdateRequest, source.Token)).Value);
        Assert.AreSame(consent, ((OkObjectResult)await endpoint.UpdateConsent(
            circleId, new UpdateLocationConsentRequest(false), source.Token)).Value);
    }

    [TestMethod]
    [DataRow("invalid", 400, DisplayName = "UT181_01_Update_ServiceError_MapsHttpStatus")]
    [DataRow("missing", 404, DisplayName = "UT181_02_Update_ServiceError_MapsHttpStatus")]
    [DataRow("forbidden", 403, DisplayName = "UT181_03_Update_ServiceError_MapsHttpStatus")]
    [DataRow("conflict", 409, DisplayName = "UT181_04_Update_ServiceError_MapsHttpStatus")]
    public async Task UpdateMapsValidationAuthorizationAndStaleSessionFailures(string failure, int expectedStatus)
    {
        // Arrange: Chuẩn bị dịch vụ cập nhật vị trí báo lỗi theo từng tình huống.
        // Act: Gọi Update với dữ liệu của từng trường hợp.
        // Assert: Xác minh trả đúng mã HTTP của từng lỗi.
        var userId = Guid.NewGuid();
        var service = new Mock<ILiveLocationService>(MockBehavior.Strict);
        var exception = failure switch
        {
            "invalid" => (Exception)new ArgumentException("Invalid coordinate."),
            "missing" => new KeyNotFoundException(),
            "forbidden" => new UnauthorizedAccessException(),
            "conflict" => new InvalidOperationException("Location sharing is no longer active."),
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };
        service.Setup(s => s.UpdateAsync(userId, UpdateRequest, default)).ThrowsAsync(exception);

        var result = await CreateController(service.Object, userId.ToString()).Update(UpdateRequest, default);

        var status = result switch
        {
            ForbidResult => StatusCodes.Status403Forbidden,
            ObjectResult response => response.StatusCode,
            StatusCodeResult response => response.StatusCode,
            _ => throw new AssertFailedException($"Unexpected response type {result.GetType().Name}.")
        };
        Assert.AreEqual(expectedStatus, status);
    }

    private static SafetyCircleLiveLocationController CreateController(
        ILiveLocationService service, string? subject, string claimType = ClaimTypes.NameIdentifier)
    {
        Claim[] claims = subject is null ? [] : [new Claim(claimType, subject)];
        return new SafetyCircleLiveLocationController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
                }
            }
        };
    }
}
