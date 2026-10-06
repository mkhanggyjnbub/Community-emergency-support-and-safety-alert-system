using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Supporter")]
[Route("api/[controller]")]
public sealed class SafetyCircleController : ControllerBase
{
    private readonly ISafetyCircleService _safetyCircleService;

    public SafetyCircleController(ISafetyCircleService safetyCircleService)
    {
        _safetyCircleService = safetyCircleService;
    }

    [HttpGet("overview")]
    [ProducesResponseType<SafetyCircleOverviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SafetyCircleOverviewResponse>> GetOverview(
        CancellationToken cancellationToken)
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var overview = await _safetyCircleService.GetOverviewAsync(userId, cancellationToken);
        return overview is null ? NotFound() : Ok(overview);
    }

    [HttpGet("memberships")]
    [ProducesResponseType<IReadOnlyList<SafetyCircleMembershipResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<SafetyCircleMembershipResponse>>> GetMemberships(
        CancellationToken cancellationToken)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty)
            return Unauthorized();

        return Ok(await _safetyCircleService.GetMembershipsAsync(userId, cancellationToken));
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

    [HttpPost("join-requests")]
    [ProducesResponseType<SafetyCircleJoinRequestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SafetyCircleJoinRequestResponse>> RequestToJoin(
        [FromBody] CreateSafetyCircleJoinRequest request,
        CancellationToken cancellationToken)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty) return Unauthorized();

        try
        {
            return Ok(await _safetyCircleService.RequestToJoinAsync(userId, request.Code, cancellationToken));
        }
        catch (ArgumentException)
        {
            return BadRequest(new { message = "Enter a valid Safety Circle code." });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "No Safety Circle was found for this code." });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpGet("member-preview")]
    public async Task<ActionResult<SafetyCircleMemberPreviewResponse>> PreviewMember(
        [FromQuery] string? code, CancellationToken cancellationToken)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claim, out var userId) || userId == Guid.Empty) return Unauthorized();
        try
        {
            return Ok(await _safetyCircleService.PreviewMemberByCodeAsync(userId, code, cancellationToken));
        }
        catch (ArgumentException) { return BadRequest(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException error) { return Conflict(new { message = error.Message }); }
    }

    [HttpPost("members/by-code")]
    public async Task<ActionResult<SafetyCircleMemberResponse>> AddMemberByCode(
        [FromBody] CreateSafetyCircleJoinRequest request, CancellationToken cancellationToken)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claim, out var userId) || userId == Guid.Empty) return Unauthorized();
        try
        {
            return Ok(await _safetyCircleService.AddMemberByCodeAsync(userId, request.Code, cancellationToken));
        }
        catch (ArgumentException) { return BadRequest(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException error) { return Conflict(new { message = error.Message }); }
    }

    [HttpGet("join-preview")]
    [ProducesResponseType<SafetyCircleJoinPreviewResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SafetyCircleJoinPreviewResponse>> GetJoinPreview(
        [FromQuery] string? code,
        CancellationToken cancellationToken)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty) return Unauthorized();
        try
        {
            return Ok(await _safetyCircleService.GetJoinPreviewAsync(userId, code, cancellationToken));
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }

    [HttpPost("join-requests/{memberId:guid}/approve")]
    public Task<IActionResult> ApproveJoinRequest(Guid memberId, CancellationToken cancellationToken) =>
        ReviewJoinRequest(memberId, true, cancellationToken);

    [HttpPost("join-requests/{memberId:guid}/decline")]
    public Task<IActionResult> DeclineJoinRequest(Guid memberId, CancellationToken cancellationToken) =>
        ReviewJoinRequest(memberId, false, cancellationToken);

    private async Task<IActionResult> ReviewJoinRequest(
        Guid memberId, bool approve, CancellationToken cancellationToken)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(claimValue, out var userId) || userId == Guid.Empty) return Unauthorized();

        try
        {
            await _safetyCircleService.ReviewJoinRequestAsync(userId, memberId, approve, cancellationToken);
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
