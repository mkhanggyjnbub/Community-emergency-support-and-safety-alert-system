using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.SosRequests;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Dispatcher")]
[Route("api/dispatcher/rescue-requests")]
public sealed class DispatcherRescueController(
    IDispatcherRescueService dispatcherRescueService) : ControllerBase
{
    [HttpGet("additional-requests")]
    [ProducesResponseType<IReadOnlyList<AdditionalRescueRequestResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AdditionalRescueRequestResponse>>> GetAdditionalRequests(
        CancellationToken cancellationToken) =>
        Ok(await dispatcherRescueService.GetAdditionalRequestsAsync(cancellationToken));

    [HttpGet("{sosRequestId:guid}/supporters")]
    [ProducesResponseType<IReadOnlyList<DispatcherSupporterCandidateResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<DispatcherSupporterCandidateResponse>>> GetSupporters(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        if (sosRequestId == Guid.Empty) return BadRequest();
        return Ok(await dispatcherRescueService.GetSupportersAsync(
            sosRequestId, cancellationToken));
    }

    [HttpPost("{sosRequestId:guid}/supporter-invitations")]
    [ProducesResponseType<InviteSupporterResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InviteSupporterResponse>> InviteSupporter(
        Guid sosRequestId,
        [FromBody] InviteSupporterRequest request,
        CancellationToken cancellationToken)
    {
        if (sosRequestId == Guid.Empty || request.SupporterUserId == Guid.Empty)
            return BadRequest();
        var dispatcherId = ResolveDispatcherId();
        if (dispatcherId is null) return Unauthorized();
        return Ok(await dispatcherRescueService.InviteSupporterAsync(
            dispatcherId.Value,
            sosRequestId,
            request.SupporterUserId,
            cancellationToken));
    }

    private Guid? ResolveDispatcherId()
    {
        if (!string.Equals(
                User.FindFirstValue(AuthConstants.LoginTypeClaim),
                AuthConstants.StaffLoginType,
                StringComparison.OrdinalIgnoreCase))
            return null;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
