using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Accounts;
using SOS.Shared.Contracts.Staff;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.AdministratorStaff)]
[Route("api/[controller]")]
public sealed class StaffController : ControllerBase
{
    private readonly IStaffService _staffService;

    public StaffController(IStaffService staffService)
    {
        _staffService = staffService;
    }

    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<StaffAccountResponse>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StaffAccountResponse>>>> GetAll(
        CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<StaffAccountResponse>>.Ok(
            await _staffService.GetAllAsync(cancellationToken)));

    [HttpGet("{staffId:guid}")]
    [ProducesResponseType<ApiResponse<StaffAccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<StaffAccountResponse>>> GetById(
        Guid staffId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(ApiResponse<StaffAccountResponse>.Ok(
                await _staffService.GetByIdAsync(staffId, cancellationToken)));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Staff account not found."));
        }
    }

    [HttpPost]
    [ProducesResponseType<ApiResponse<StaffAccountResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<StaffAccountResponse>>> Create(
        [FromBody] CreateStaffRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStaffId(out var currentStaffId))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        try
        {
            var response = await _staffService.CreateAsync(
                currentStaffId,
                request,
                cancellationToken);
            return CreatedAtAction(
                nameof(GetById),
                new { staffId = response.StaffId },
                ApiResponse<StaffAccountResponse>.Ok(
                    response,
                    "Staff account created successfully."));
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

    [HttpPut("{staffId:guid}")]
    [ProducesResponseType<ApiResponse<StaffAccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<StaffAccountResponse>>> Update(
        Guid staffId,
        [FromBody] UpdateStaffRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStaffId(out var currentStaffId))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        try
        {
            return Ok(ApiResponse<StaffAccountResponse>.Ok(
                await _staffService.UpdateAsync(
                    currentStaffId,
                    staffId,
                    request,
                    cancellationToken),
                "Staff account updated successfully."));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Staff account not found."));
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

    [HttpPatch("{staffId:guid}/status")]
    [ProducesResponseType<ApiResponse<StaffAccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<StaffAccountResponse>>> UpdateStatus(
        Guid staffId,
        [FromBody] UpdateAccountStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStaffId(out var currentStaffId))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        try
        {
            return Ok(ApiResponse<StaffAccountResponse>.Ok(
                await _staffService.UpdateStatusAsync(
                    currentStaffId,
                    staffId,
                    request.Status,
                    cancellationToken),
                "Staff status updated successfully."));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Staff account not found."));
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

    private bool TryGetCurrentStaffId(out Guid staffId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out staffId) && staffId != Guid.Empty;
    }
}
