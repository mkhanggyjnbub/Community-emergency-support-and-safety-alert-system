using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.SosRequests;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class SosRequestControllerTests
{
    [TestMethod]
    [TestCategory("UT186-01")]
    public void UT186_01_SosRequestController_ControllerRequiresAuthentication_ControllerRequiresAuthentication()
    {
        var attribute = typeof(SosRequestController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .SingleOrDefault();

        Assert.IsNotNull(attribute);
    }

    [TestMethod]
    [TestCategory("UT184-01")]
    public async Task UT184_01_Create_CreateUsesAuthenticatedClaimAsRequester_CreateUsesAuthenticatedClaimAsRequester()
    {
        var authenticatedUserId = Guid.NewGuid();
        var service = new SosRequestServiceStub();
        var controller = new SosRequestController(
            service,
            Mock.Of<ISosCompletionService>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            [
                                new Claim(
                                    ClaimTypes.NameIdentifier,
                                    authenticatedUserId.ToString())
                            ],
                            "test"))
                }
            }
        };
        var request = new CreateSosRequest
        {
            ClientRequestId = Guid.NewGuid(),
            MessageSnapshot = "Help",
            DangerLevel = "high"
        };

        await controller.Create(
            request,
            request.ClientRequestId.ToString(),
            CancellationToken.None);

        Assert.AreEqual(authenticatedUserId, service.CreateRequesterUserId);
    }

    [TestMethod]
    [TestCategory("UT185-01")]
    public void UT185_01_GetTracking_GetTrackingAllowsDispatcherAndRequestingUsers_GetTrackingAllowsDispatcherAndRequestingUsers()
    {
        var method = typeof(SosRequestController).GetMethod(nameof(SosRequestController.GetTracking));
        var attribute = method?.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .SingleOrDefault();

        Assert.IsNotNull(attribute);
        Assert.AreEqual("Dispatcher,Customer,Supporter", attribute.Roles);
    }

    [TestMethod]
    [DataRow(nameof(SosRequestController.ConfirmCompletion), DisplayName = "UT182_01_ConfirmCompletion_RequesterActionsAllowCustomerAndSupporterRequestersConfirmCompletion_RequesterActionsAllowCustomerAndSupporterRequesters")]
    [DataRow(nameof(SosRequestController.ContinueSupport), DisplayName = "UT183_01_ContinueSupport_RequesterActionsAllowCustomerAndSupporterRequestersContinueSupport_RequesterActionsAllowCustomerAndSupporterRequestersContinueSupport")]
    [DataRow(nameof(SosRequestController.UpdateLocation), DisplayName = "UT187_01_UpdateLocation_RequesterActionsAllowCustomerAndSupporterRequestersUpdateLocation_RequesterActionsAllowCustomerAndSupporterRequesters")]
    public void RequesterActions_AllowCustomerAndSupporterRequesters(string methodName)
    {
        var method = typeof(SosRequestController).GetMethod(methodName);
        var attribute = method?.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .SingleOrDefault();

        Assert.IsNotNull(attribute);
        Assert.AreEqual("Customer,Supporter", attribute.Roles);
    }

    [TestMethod]
    [TestCategory("UT187-02")]
    public async Task UT187_02_UpdateLocation_UpdateLocationUsesAuthenticatedRequesterAndReturnsNoContent_UpdateLocationUsesAuthenticatedRequesterAndReturnsNoContent()
    {
        var requesterId = Guid.NewGuid();
        var sosId = Guid.NewGuid();
        var service = new Mock<ISosRequestService>();
        var controller = new SosRequestController(service.Object, Mock.Of<ISosCompletionService>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim(ClaimTypes.NameIdentifier, requesterId.ToString())], "test"))
                }
            }
        };
        var request = new UpdateSosLocationRequest
        {
            Latitude = 10.78, Longitude = 106.71, LocationCapturedAt = DateTimeOffset.UtcNow
        };
        var result = await controller.UpdateLocation(sosId, request, CancellationToken.None);
        Assert.IsInstanceOfType<NoContentResult>(result);
        service.Verify(s => s.UpdateLocationAsync(requesterId, sosId, request, CancellationToken.None), Times.Once);
    }

    private sealed class SosRequestServiceStub : ISosRequestService
    {
        public Guid? CreateRequesterUserId { get; private set; }

        public Task<IReadOnlyList<ActiveSosMapResponse>> GetActiveForMapAsync(
            Guid actorId, string loginType, string role,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ActiveSosMapResponse>>([]);

        public Task<SosTrackingResponse> GetTrackingForDispatcherAsync(
            Guid sosRequestId, string loginType, string role,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SosTrackingResponse> GetTrackingForRequesterAsync(
            Guid sosRequestId, Guid requesterUserId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CreateSosResponse> CreateAsync(
            Guid requesterUserId,
            CreateSosRequest request,
            CancellationToken cancellationToken = default)
        {
            CreateRequesterUserId = requesterUserId;
            return Task.FromResult(new CreateSosResponse
            {
                SosRequestId = request.ClientRequestId,
                ClientRequestId = request.ClientRequestId,
                Status = "pending",
                TriggeredAt = DateTimeOffset.UtcNow,
                Created = true
            });
        }

        public Task UpdateLocationAsync(
            Guid requesterUserId, Guid sosRequestId, UpdateSosLocationRequest request,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<CloseSosResponse> CloseAsync(
            Guid requesterUserId,
            Guid sosRequestId,
            CloseSosRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
