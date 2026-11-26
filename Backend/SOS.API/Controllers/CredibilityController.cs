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
    private readonly ICredibilityAccessService _credibilityAccessService;
    private readonly ILogger<CredibilityController> _logger;

    public CredibilityController(
        ICredibilityService credibilityService,
        ICredibilityAccessService credibilityAccessService,
        ILogger<CredibilityController> logger)
    {
        _credibilityService = credibilityService;
        _credibilityAccessService = credibilityAccessService;
        _logger = logger;
    }

    [HttpGet("access")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityAccessStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAccess(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentActor(out var currentUserId, out _))
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));

        var result = await _credibilityAccessService.GetAccessStatusAsync(
            currentUserId,
            cancellationToken);
        return Ok(ApiResponse<CredibilityAccessStatusDto>.Ok(
            result,
            "Current credibility access retrieved successfully."));
    }

    [HttpGet("access/preview")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<IActionResult> GetMyAccessPreview([FromQuery] int? score, CancellationToken cancellationToken)
    {
        if (!TryGetCurrentActor(out var currentUserId, out _))
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
        if (score is not (>= 0 and <= 100))
            return BadRequest(ApiResponse<object>.Fail("A score between 0 and 100 is required."));

        var result = await _credibilityAccessService.GetAccessPreviewAsync(currentUserId, score.Value, cancellationToken);
        return Ok(ApiResponse<CredibilityAccessStatusDto>.Ok(result));
    }

    [HttpGet("access/usage")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityAccessStatusDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> GetMyAccessUsage(CancellationToken cancellationToken) =>
        GetMyAccess(cancellationToken);

    [HttpGet("users/{userId:guid}/access")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityAccessStatusDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserAccess(
        [FromRoute] Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("A target user is required."));

        var result = await _credibilityAccessService.GetAccessStatusAsync(userId, cancellationToken);
        return Ok(ApiResponse<CredibilityAccessStatusDto>.Ok(
            result,
            "User credibility access retrieved successfully."));
    }

    [HttpGet("current")]
    [Authorize(Roles = "Customer,Supporter,Administrator,Dispatcher")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentCredibility(
        [FromQuery] Guid? targetUserId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentActor(out var currentUserId, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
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
            _logger.LogError(exception, "Failed to retrieve current credibility for actor {ActorId}.", currentUserId);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected database or system error occurred."));
        }
    }

    [HttpGet("history")]
    [Authorize(Roles = "Customer,Supporter,Dispatcher,Administrator")]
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
        if (!TryGetCurrentActor(out var currentUserId, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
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
            _logger.LogError(exception, "Failed to retrieve credibility history for actor {ActorId}.", currentUserId);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected database or system error occurred."));
        }
    }

    [HttpPost("update")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateCredibilityPoint(
        [FromBody] UpdateCredibilityRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentActor(out var currentUserId, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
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
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to update credibility for actor {ActorId}.", currentUserId);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected database or system error occurred."));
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

    [HttpGet("check-in")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityCheckInDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCheckInStatus(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentActor(out var currentUserId, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
        }

        try
        {
            var result = await _credibilityService.GetCheckInStatusAsync(
                currentUserId,
                currentUserRole,
                cancellationToken);
            return Ok(ApiResponse<CredibilityCheckInDto>.Ok(result));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpPost("check-in")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityCheckInDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentActor(out var currentUserId, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
        }

        try
        {
            var result = await _credibilityService.CheckInAsync(
                currentUserId,
                currentUserRole,
                cancellationToken);
            return Ok(ApiResponse<CredibilityCheckInDto>.Ok(
                result,
                result.RewardPoints > 0
                    ? $"Check-in successful. You earned {result.RewardPoints} credibility point."
                    : result.CredibilityScore >= 100
                        ? "Check-in successful. Your credibility score is already at the maximum of 100."
                        : "Check-in successful."));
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

    [HttpGet("restore-requests/accounts")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    public async Task<IActionResult> GetRestoreAccounts(
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetRestoreReviewer(out _, out var role))
            return Unauthorized(ApiResponse<object>.Fail("A staff session is required."));

        try
        {
            var accounts = await _credibilityService.GetRestoreAccountsAsync(role, status, search, pageNumber, pageSize, cancellationToken);
            return Ok(ApiResponse<CredibilityRestoreAccountsResponseDto>.Ok(accounts));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("restore-requests/{restoreRequestId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    public async Task<IActionResult> GetRestoreRequest(Guid restoreRequestId, CancellationToken cancellationToken)
    {
        if (!TryGetRestoreReviewer(out _, out var role))
            return Unauthorized(ApiResponse<object>.Fail("A staff session is required."));

        try
        {
            var request = await _credibilityService.GetRestoreRequestAsync(role, restoreRequestId, cancellationToken);
            return Ok(ApiResponse<CredibilityRestoreRequestListItemDto>.Ok(request));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("restore-requests")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityRestoreRequestListResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRestoreRequests(
        [FromQuery] Guid? targetUserId,
        [FromQuery] string? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetRestoreReviewer(out _, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
        }

        try
        {
            var result = await _credibilityService.GetRestoreRequestsAsync(
                currentUserRole,
                new CredibilityRestoreRequestListRequestDto(targetUserId, status, pageNumber, pageSize),
                cancellationToken);
            return Ok(ApiResponse<CredibilityRestoreRequestListResponseDto>.Ok(
                result,
                "Credibility restore requests retrieved successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpPost("restore-requests/{restoreRequestId:guid}/review")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [ProducesResponseType(typeof(ApiResponse<CredibilityRestoreRequestListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReviewRestoreRequest(
        [FromRoute] Guid restoreRequestId,
        [FromBody] ReviewCredibilityRestoreRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetRestoreReviewer(out var reviewerStaffId, out var currentUserRole))
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated staff account is required."));
        }

        try
        {
            var result = await _credibilityService.ReviewRestoreRequestAsync(
                reviewerStaffId,
                currentUserRole,
                restoreRequestId,
                request,
                cancellationToken);
            return Ok(ApiResponse<CredibilityRestoreRequestListItemDto>.Ok(
                result,
                "Credibility restore request reviewed successfully."));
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

    private bool TryGetRestoreReviewer(out Guid actorId, out string role) =>
        TryGetCurrentActor(out actorId, out role) &&
        User.FindFirstValue(SOS.Shared.Constants.AuthConstants.LoginTypeClaim) == SOS.Shared.Constants.AuthConstants.StaffLoginType;

    private bool TryGetCurrentActor(out Guid actorId, out string actorRole)
    {
        var actorIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        actorRole = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        return Guid.TryParse(actorIdValue, out actorId) &&
               actorId != Guid.Empty &&
               !string.IsNullOrWhiteSpace(actorRole);
    }
}
