using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class RescueControllerTests
{
    [TestMethod]
    [TestCategory("UT177-01")]
    public async Task UT177_01_GetHistory_GetHistoryUsesAuthenticatedSupporterAndRequestedPage_GetHistoryUsesAuthenticatedSupporterAndRequestedPage()
    {
        var supporterId = Guid.CreateVersion7();
        var service = new RescueServiceStub();
        var controller = new RescueController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, supporterId.ToString()),
                        new Claim(AuthConstants.LoginTypeClaim, AuthConstants.UserLoginType),
                        new Claim(ClaimTypes.Role, "Supporter")
                    ], "test"))
                }
            }
        };

        var result = await controller.GetHistory(3, 25);

        Assert.IsInstanceOfType<OkObjectResult>(result.Result);
        Assert.AreEqual(supporterId, service.HistorySupporterUserId);
        Assert.AreEqual(3, service.HistoryPage);
        Assert.AreEqual(25, service.HistoryPageSize);
    }

    private sealed class RescueServiceStub : IRescueService
    {
        public Guid? HistorySupporterUserId { get; private set; }
        public int HistoryPage { get; private set; }
        public int HistoryPageSize { get; private set; }

        public Task<IReadOnlyList<AvailableRescueResponse>> GetAvailableAsync(
            Guid supporterUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AvailableRescueResponse>>([]);

        public Task<RescueDetailResponse> GetDetailAsync(
            Guid supporterUserId,
            Guid rescueRequestId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<RescueHistoryResponse> GetHistoryAsync(
            Guid supporterUserId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            HistorySupporterUserId = supporterUserId;
            HistoryPage = page;
            HistoryPageSize = pageSize;
            return Task.FromResult(new RescueHistoryResponse([], 0, page, pageSize, 0));
        }

        public Task<AcceptRescueResponse> AcceptAsync(
            Guid supporterUserId,
            Guid sosRequestId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CancelRescueResponse> CancelAsync(
            Guid supporterUserId,
            Guid rescueRequestId,
            CancelRescueRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CreateAdditionalRescueResponse> CreateAdditionalRequestAsync(
            Guid supporterUserId,
            Guid rescueRequestId,
            CreateAdditionalRescueRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SubmitRescueCompletionResponse> SubmitCompletionAsync(
            Guid supporterUserId,
            Guid rescueRequestId,
            SubmitRescueCompletionRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<RescueCompletionReviewPageResponse> GetPendingReviewsAsync(
            int page,
            int pageSize,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<RescueCompletionReviewItemResponse> GetReviewDetailAsync(
            Guid rescueRequestId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ReviewRescueCompletionResponse> ReviewCompletionAsync(
            Guid dispatcherStaffId,
            Guid rescueRequestId,
            ReviewRescueCompletionRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
