using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SafetyCircleController : ControllerBase
{
    private readonly ISafetyCircleService _safetyCircleService;

    public SafetyCircleController(ISafetyCircleService safetyCircleService)
    {
        _safetyCircleService = safetyCircleService;
    }

    [HttpGet("members")]
    [ProducesResponseType<IReadOnlyList<SafetyCircleMemberResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<SafetyCircleMemberResponse>>> GetMembers(
        CancellationToken cancellationToken)
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var members = await _safetyCircleService.GetMembersAsync(
            userId,
            cancellationToken);
        return Ok(members);
    }

    [HttpPatch("{memberId:guid}/name")]
    [ProducesResponseType<SafetyCircleMemberResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SafetyCircleMemberResponse>> UpdateEvocativeName(
        Guid memberId,
        [FromBody] UpdateSafetyCircleMemberNameRequest request,
        CancellationToken cancellationToken)
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var member = await _safetyCircleService.UpdateEvocativeNameAsync(
                userId,
                memberId,
                request.NewName,
                cancellationToken);
            return Ok(member);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
    }

    [HttpDelete("{memberId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteMember(
        Guid memberId,
        CancellationToken cancellationToken)
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            await _safetyCircleService.DeleteMemberAsync(
                userId,
                memberId,
                cancellationToken);
            return Ok();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
    }
}
