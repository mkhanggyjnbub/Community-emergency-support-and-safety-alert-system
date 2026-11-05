using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.ViolationBehaviors;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/violation-behaviors")]
public sealed class ViolationBehaviorsController : ControllerBase
{
    private readonly IViolationBehaviorService _service;

    public ViolationBehaviorsController(IViolationBehaviorService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator,Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<ViolationBehaviorListDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get(
        [FromQuery] ViolationBehaviorQueryDto query,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetAsync(
                query,
                User.IsInRole("Administrator"),
                cancellationToken);
            return Ok(ApiResponse<ViolationBehaviorListDto>.Ok(result));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("{behaviorId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator,Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<ViolationBehaviorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid behaviorId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.GetByIdAsync(
                behaviorId,
                User.IsInRole("Administrator"),
                cancellationToken);
            return Ok(ApiResponse<ViolationBehaviorDto>.Ok(result));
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
    [ProducesResponseType(typeof(ApiResponse<ViolationBehaviorDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateViolationBehaviorDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CreateAsync(request, cancellationToken);
            return CreatedAtAction(
                nameof(GetById),
                new { behaviorId = result.BehaviorId },
                ApiResponse<ViolationBehaviorDto>.Ok(result, "Violation behavior created successfully."));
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

    [HttpPut("{behaviorId:guid}")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<ViolationBehaviorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid behaviorId,
        [FromBody] UpdateViolationBehaviorDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.UpdateAsync(behaviorId, request, cancellationToken);
            return Ok(ApiResponse<ViolationBehaviorDto>.Ok(result, "Violation behavior updated successfully."));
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

    [HttpDelete("{behaviorId:guid}")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid behaviorId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _service.DeleteAsync(behaviorId, cancellationToken);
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
}
