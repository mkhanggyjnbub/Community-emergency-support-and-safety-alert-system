using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.SosRequests;
using SOS.Shared.Constants;
using SOS.API.Contracts.Rescue;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SosRequestController : ControllerBase
{
    private readonly ISosRequestService _sosRequestService;
    private readonly ISosCompletionService _sosCompletionService;

    public SosRequestController(
        ISosRequestService sosRequestService,
        ISosCompletionService sosCompletionService)
    {
        _sosRequestService = sosRequestService;
        _sosCompletionService = sosCompletionService;
    }

    [HttpPost("{sosRequestId:guid}/completion-confirmation/confirm")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType<SosCompletionDecisionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SosCompletionDecisionResponse>> ConfirmCompletion(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        var requesterUserId = ResolveRequesterUserId();
        if (requesterUserId is null) return Unauthorized();
        return Ok(await _sosCompletionService.ConfirmAsync(
            sosRequestId, requesterUserId.Value, cancellationToken));
    }

    [HttpPost("{sosRequestId:guid}/completion-confirmation/continue")]
    [Authorize(Roles = "Customer,Supporter")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    [ProducesResponseType<SosCompletionDecisionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SosCompletionDecisionResponse>> ContinueSupport(
        Guid sosRequestId,
        [FromForm] ContinueSosSupportForm form,
        CancellationToken cancellationToken)
    {
        var requesterUserId = ResolveRequesterUserId();
        if (requesterUserId is null) return Unauthorized();
        await using var image = form.Image?.OpenReadStream();
        return Ok(await _sosCompletionService.ContinueAsync(
            sosRequestId,
            requesterUserId.Value,
            new ContinueSosSupportRequest
            {
                Reason = form.Reason,
                Description = form.Description,
                Image = image,
                ImageFileName = form.Image?.FileName,
                ImageContentType = form.Image?.ContentType,
                ImageSizeBytes = form.Image?.Length
            },
            cancellationToken));
    }

    [HttpGet("active")]
    [Authorize(Roles = "Customer,Supporter,Dispatcher")]
    [ProducesResponseType<IReadOnlyList<ActiveSosMapResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ActiveSosMapResponse>>> GetActive(
        CancellationToken cancellationToken)
    {
        var actorId = ResolveRequesterUserId();
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (actorId is null || string.IsNullOrWhiteSpace(loginType) ||
            string.IsNullOrWhiteSpace(role))
        {
            return Unauthorized();
        }

        return Ok(await _sosRequestService.GetActiveForMapAsync(
            actorId.Value,
            loginType,
            role,
            cancellationToken));
    }

    [HttpGet("{sosRequestId:guid}/map-details")]
    [Authorize(Roles = "Customer,Supporter,Dispatcher")]
    [ProducesResponseType<SosMapDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SosMapDetailResponse>> GetMapDetails(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        var actorId = ResolveRequesterUserId();
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (actorId is null || string.IsNullOrWhiteSpace(loginType) ||
            string.IsNullOrWhiteSpace(role))
            return Unauthorized();

        try
        {
            return Ok(await _sosRequestService.GetMapDetailAsync(
                sosRequestId,
                actorId.Value,
                loginType,
                role,
                cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpGet("monitoring")]
    [Authorize(Roles = "Dispatcher")]
    [ProducesResponseType<IReadOnlyList<ActiveSosMapResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ActiveSosMapResponse>>> GetMonitoring(
        CancellationToken cancellationToken)
    {
        var actorId = ResolveRequesterUserId();
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (actorId is null || string.IsNullOrWhiteSpace(loginType) ||
            string.IsNullOrWhiteSpace(role))
            return Unauthorized();

        try
        {
            return Ok(await _sosRequestService.GetForDispatcherMonitoringAsync(
                actorId.Value,
                loginType,
                role,
                cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpGet("{sosRequestId:guid}/tracking")]
    [Authorize(Roles = "Dispatcher,Customer,Supporter")]
    [ProducesResponseType<SosTrackingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SosTrackingResponse>> GetTracking(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (string.IsNullOrWhiteSpace(loginType) || string.IsNullOrWhiteSpace(role))
            return Unauthorized();

        try
        {
            if (string.Equals(loginType, AuthConstants.StaffLoginType,
                    StringComparison.OrdinalIgnoreCase))
                return Ok(await _sosRequestService.GetTrackingForDispatcherAsync(
                    sosRequestId,
                    loginType,
                    role,
                    cancellationToken));

            var requesterUserId = ResolveRequesterUserId();
            if (requesterUserId is null) return Unauthorized();
            return Ok(await _sosRequestService.GetTrackingForRequesterAsync(
                sosRequestId,
                requesterUserId.Value,
                cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    [ProducesResponseType<CreateSosResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<CreateSosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CreateSosResponse>> Create(
        [FromBody] CreateSosRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!IsIdempotencyKeyValid(request.ClientRequestId, idempotencyKey))
        {
            return BadRequest();
        }

        var requesterUserId = ResolveRequesterUserId();
        if (requesterUserId is null)
        {
            return Unauthorized();
        }

        return await CreateResponseAsync(
            requesterUserId.Value,
            request,
            cancellationToken);
    }

    [HttpPut("{sosRequestId:guid}/location")]
    [Authorize(Roles = "Customer,Supporter")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateLocation(
        Guid sosRequestId,
        [FromBody] UpdateSosLocationRequest request,
        CancellationToken cancellationToken)
    {
        var requesterUserId = ResolveRequesterUserId();
        if (requesterUserId is null) return Unauthorized();
        try
        {
            await _sosRequestService.UpdateLocationAsync(
                requesterUserId.Value, sosRequestId, request, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (ArgumentException) { return BadRequest(); }
        catch (InvalidOperationException) { return Conflict(); }
    }

    [HttpPut("{sosRequestId:guid}/close")]
    [ProducesResponseType<CloseSosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CloseSosResponse>> Close(
        Guid sosRequestId,
        [FromBody] CloseSosRequest request,
        CancellationToken cancellationToken)
    {
        var requesterUserId = ResolveRequesterUserId();
        if (requesterUserId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _sosRequestService.CloseAsync(
                requesterUserId.Value,
                sosRequestId,
                request,
                cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }

    private Guid? ResolveRequesterUserId()
    {
        var claimValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        if (Guid.TryParse(claimValue, out var authenticatedUserId))
        {
            return authenticatedUserId;
        }

        return null;
    }

    private static bool IsIdempotencyKeyValid(
        Guid clientRequestId,
        string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return true;
        }

        return Guid.TryParse(idempotencyKey, out var headerValue)
            && headerValue == clientRequestId;
    }

    private async Task<ActionResult<CreateSosResponse>> CreateResponseAsync(
        Guid requesterUserId,
        CreateSosRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _sosRequestService.CreateAsync(
                requesterUserId,
                request,
                cancellationToken);
            return response.Created
                ? StatusCode(StatusCodes.Status201Created, response)
                : Ok(response);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest();
        }
        catch (InvalidOperationException)
        {
            return Conflict();
        }
    }
}
