using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CredibilityController : ControllerBase
{
    private readonly ICredibilityService _credibilityService;
    private static readonly Guid DefaultDemoUserId = Guid.Parse("0199a001-0000-7000-8000-000000000001");

    public CredibilityController(ICredibilityService credibilityService)
    {
        _credibilityService = credibilityService;
    }

    [HttpGet("current")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<CredibilityResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentCredibility(
        [FromQuery] Guid? targetUserId,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid currentUserId;
        string currentUserRole;

        if (Guid.TryParse(userIdValue, out var parsedId) && parsedId != Guid.Empty)
        {
            currentUserId = parsedId;
            currentUserRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        }
        else
        {
            // Standalone Demo Fallback: When no JWT login token is present, act as Admin querying requested or default user
            currentUserId = targetUserId ?? DefaultDemoUserId;
            currentUserRole = "Admin";
        }

        var request = new CredibilityRequestDto(targetUserId ?? currentUserId);

        try
        {
            var result = await _credibilityService.GetCurrentCredibilityAsync(
                currentUserId,
                currentUserRole,
                request,
                cancellationToken);

            return Ok(ApiResponse<CredibilityResponseDto>.Ok(result, "Current credibility score retrieved successfully."));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
        catch (Exception exception)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected database or system error occurred.", exception.Message));
        }
    }

    [HttpGet("history")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<CredibilityHistoryListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCredibilityHistory(
        [FromQuery] Guid? targetUserId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? searchReason = null,
        CancellationToken cancellationToken = default)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid currentUserId;
        string currentUserRole;

        if (Guid.TryParse(userIdValue, out var parsedId) && parsedId != Guid.Empty)
        {
            currentUserId = parsedId;
            currentUserRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        }
        else
        {
            currentUserId = targetUserId ?? DefaultDemoUserId;
            currentUserRole = "Admin";
        }

        var request = new CredibilityHistoryRequestDto(
            TargetUserId: targetUserId ?? currentUserId,
            PageNumber: pageNumber,
            PageSize: pageSize,
            FromDate: fromDate,
            ToDate: toDate,
            SearchReason: searchReason
        );

        try
        {
            var result = await _credibilityService.GetCredibilityHistoryAsync(
                currentUserId,
                currentUserRole,
                request,
                cancellationToken);

            return Ok(ApiResponse<CredibilityHistoryListResponseDto>.Ok(result, "Credibility history retrieved successfully."));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
        catch (Exception exception)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected database or system error occurred.", exception.Message));
        }
    }

    [HttpPost("update")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<CredibilityResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCredibilityPoint(
        [FromBody] UpdateCredibilityRequestDto request,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        Guid currentUserId;
        string currentUserRole;

        if (Guid.TryParse(userIdValue, out var parsedId) && parsedId != Guid.Empty)
        {
            currentUserId = parsedId;
            currentUserRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        }
        else
        {
            currentUserId = DefaultDemoUserId;
            currentUserRole = "Admin";
        }

        try
        {
            var result = await _credibilityService.UpdateCredibilityPointAsync(
                currentUserId,
                currentUserRole,
                request,
                cancellationToken);

            return Ok(ApiResponse<CredibilityResponseDto>.Ok(result, "Credibility point updated successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
        catch (Exception exception)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected database or system error occurred.", exception.Message));
        }
    }

    [HttpPost("restore-requests")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityRestoreRequestResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateRestoreRequest(
        [FromBody] CreateCredibilityRestoreRequestDto request,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(userIdValue, out var currentUserId) || currentUserId == Guid.Empty)
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
        }

        var currentUserRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        try
        {
            var result = await _credibilityService.CreateRestoreRequestAsync(
                currentUserId,
                currentUserRole,
                request,
                cancellationToken);

            return StatusCode(
                StatusCodes.Status201Created,
                ApiResponse<CredibilityRestoreRequestResponseDto>.Ok(
                    result,
                    "Credibility restore request created successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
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
