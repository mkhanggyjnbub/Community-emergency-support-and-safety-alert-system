using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/rescue-reviews")]
[Authorize(Roles = "Dispatcher")]
public sealed class RescueReviewsController(IRescueService rescueService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<RescueCompletionReviewPageResponse>> GetPending(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (ResolveDispatcherId() is null) return Unauthorized();
        return Ok(await rescueService.GetPendingReviewsAsync(page, pageSize, cancellationToken));
    }

    [HttpGet("{rescueRequestId:guid}")]
    public async Task<ActionResult<RescueCompletionReviewItemResponse>> GetDetail(
        Guid rescueRequestId,
        CancellationToken cancellationToken)
    {
        if (ResolveDispatcherId() is null) return Unauthorized();
        return Ok(await rescueService.GetReviewDetailAsync(rescueRequestId, cancellationToken));
    }

    [HttpPost("{rescueRequestId:guid}/decision")]
    public async Task<ActionResult<ReviewRescueCompletionResponse>> Review(
        Guid rescueRequestId,
        [FromBody] ReviewRescueCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var dispatcherId = ResolveDispatcherId();
        if (dispatcherId is null) return Unauthorized();
        return Ok(await rescueService.ReviewCompletionAsync(
            dispatcherId.Value,
            rescueRequestId,
            request,
            cancellationToken));
    }

    private Guid? ResolveDispatcherId()
    {
        if (User.FindFirstValue(AuthConstants.LoginTypeClaim) != AuthConstants.StaffLoginType)
            return null;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
