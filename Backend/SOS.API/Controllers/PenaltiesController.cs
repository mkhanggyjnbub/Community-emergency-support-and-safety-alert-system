using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Penalties;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/penalties")]
public sealed class PenaltiesController : ControllerBase
{
    private readonly IPenaltyService _service;

    public PenaltiesController(IPenaltyService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator,Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<PenaltyListDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get(
        [FromQuery] PenaltyQueryDto query,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetAsync(
                query,
                User.IsInRole("Administrator"),
                cancellationToken);
            return Ok(ApiResponse<PenaltyListDto>.Ok(result));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("{penaltyId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator,Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<PenaltyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid penaltyId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetByIdAsync(
                penaltyId,
                User.IsInRole("Administrator"),
                cancellationToken);
            return Ok(ApiResponse<PenaltyDto>.Ok(result));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpPost]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<PenaltyDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] CreatePenaltyDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetStaffId(out var staffId))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        }

        try
        {
            var result = await _service.CreateAsync(request, staffId, cancellationToken);
            return CreatedAtAction(
                nameof(GetById),
                new { penaltyId = result.PenaltyId },
                ApiResponse<PenaltyDto>.Ok(result, "Penalty created successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpPut("{penaltyId:guid}")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<PenaltyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid penaltyId,
        [FromBody] UpdatePenaltyDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetStaffId(out var staffId))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        }

        try
        {
            var result = await _service.UpdateAsync(penaltyId, request, staffId, cancellationToken);
            return Ok(ApiResponse<PenaltyDto>.Ok(result, "Penalty version saved successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpDelete("{penaltyId:guid}")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid penaltyId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _service.DeleteAsync(penaltyId, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
    }

    private bool TryGetStaffId(out Guid staffId)
    {
        staffId = Guid.Empty;
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return string.Equals(loginType, AuthConstants.StaffLoginType, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(subject, out staffId)
            && staffId != Guid.Empty;
    }
}
