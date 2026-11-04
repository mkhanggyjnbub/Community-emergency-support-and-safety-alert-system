using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Supporter")]
[Route("api/[controller]")]
public sealed class RescueController(IRescueService rescueService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AvailableRescueResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AvailableRescueResponse>>> GetAvailable(
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.GetAvailableAsync(supporterId.Value, cancellationToken));
    }

    [HttpPost("{sosRequestId:guid}/accept")]
    [ProducesResponseType<AcceptRescueResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AcceptRescueResponse>> Accept(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.AcceptAsync(
            supporterId.Value,
            sosRequestId,
            cancellationToken));
    }

    private Guid? ResolveSupporterId()
    {
        if (User.FindFirstValue(AuthConstants.LoginTypeClaim) != AuthConstants.UserLoginType)
            return null;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
