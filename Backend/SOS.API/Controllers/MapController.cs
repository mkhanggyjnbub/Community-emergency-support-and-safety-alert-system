using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Map;
using SOS.Shared.Constants;
using SOS.Shared.Exceptions;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class MapController : ControllerBase
{
    private const string CheckpointManagerRole = "MapModerator";
    private readonly IMapService _mapService;

    public MapController(IMapService mapService)
    {
        _mapService = mapService;
    }

    [HttpGet("configuration")]
    [ProducesResponseType<MapProviderConfigurationResponse>(StatusCodes.Status200OK)]
    public ActionResult<MapProviderConfigurationResponse> GetConfiguration() =>
        Ok(_mapService.GetProviderConfiguration());

    [HttpGet("places/search")]
    [ProducesResponseType<IReadOnlyList<MapPlaceSuggestionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<MapPlaceSuggestionResponse>>> SearchPlaces(
        [FromQuery] string? query,
        CancellationToken cancellationToken)
    {
        try
        {
            var places = await _mapService.SearchPlacesAsync(query, cancellationToken);
            return Ok(places);
        }
        catch (ExternalServiceUnavailableException exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("places/detail")]
    [ProducesResponseType<MapPlaceDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<MapPlaceDetailResponse>> GetPlaceDetail(
        [FromQuery] string? refId,
        CancellationToken cancellationToken)
    {
        try
        {
            var place = await _mapService.GetPlaceDetailAsync(refId, cancellationToken);
            return place is null ? NotFound() : Ok(place);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (ExternalServiceUnavailableException exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message));
        }
    }

    [HttpGet("checkpoints")]
    [ProducesResponseType<IReadOnlyList<CheckpointResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CheckpointResponse>>> GetCheckpoints(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetCheckpointsAsync(false, cancellationToken));

    [Authorize]
    [HttpGet("checkpoints/mine")]
    public async Task<ActionResult<IReadOnlyList<CheckpointResponse>>> GetOwnedCheckpoints(
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        return userId is null
            ? Unauthorized(ApiResponse<object>.Fail("A user account is required."))
            : Ok(await _mapService.GetOwnedCheckpointsAsync(userId.Value, cancellationToken));
    }

    [HttpGet("checkpoints/{checkpointId:guid}")]
    [ProducesResponseType<CheckpointResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CheckpointResponse>> GetCheckpoint(
        Guid checkpointId,
        CancellationToken cancellationToken)
    {
        var checkpoint = await _mapService.GetCheckpointAsync(
            checkpointId,
            false,
            cancellationToken);
        return checkpoint is null ? NotFound() : Ok(checkpoint);
    }

    [HttpGet("checkpoints/{checkpointId:guid}/image")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCheckpointImage(
        Guid checkpointId,
        CancellationToken cancellationToken)
    {
        var image = await _mapService.GetCheckpointImageAsync(
            checkpointId,
            CanManageCheckpoints(),
            ResolveSubjectId(AuthConstants.UserLoginType),
            cancellationToken);
        return image is null ? NotFound() : File(image.Bytes, image.ContentType);
    }

    [Authorize]
    [HttpPost("checkpoints")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [ProducesResponseType<CheckpointResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CheckpointResponse>> CreateCheckpoint(
        [FromForm] CreateCheckpointForm form,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        if (userId is null) return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        if (form.ClientRequestId == Guid.Empty
            || !Guid.TryParse(idempotencyKey, out var headerId)
            || headerId != form.ClientRequestId)
            return BadRequest(ApiResponse<object>.Fail("Invalid idempotency key."));
        if (form.Image is null)
            return BadRequest(ApiResponse<object>.Fail("A checkpoint photo is required."));

        try
        {
            await using var content = form.Image.OpenReadStream();
            var request = new CreateCheckpointRequest(
                form.ClientRequestId,
                form.CheckpointName,
                form.Description,
                form.Latitude,
                form.Longitude,
                form.CurrentLatitude,
                form.CurrentLongitude,
                form.RiskLevel);
            var checkpoint = await _mapService.CreateCheckpointAsync(
                userId.Value,
                request,
                content,
                form.Image.FileName,
                form.Image.ContentType,
                form.Image.Length,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, checkpoint);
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

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("checkpoints/moderation")]
    public async Task<ActionResult<IReadOnlyList<CheckpointResponse>>> GetManagedCheckpoints(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetCheckpointsAsync(true, cancellationToken));

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("checkpoint-change-requests/moderation")]
    public async Task<ActionResult<IReadOnlyList<CheckpointChangeRequestResponse>>> GetPendingCheckpointChangeRequests(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetPendingCheckpointChangeRequestsAsync(cancellationToken));

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPut("checkpoint-change-requests/{changeRequestId:guid}/review")]
    public async Task<ActionResult<CheckpointChangeRequestResponse>> ReviewCheckpointChangeRequest(
        Guid changeRequestId,
        [FromBody] ReviewCheckpointChangeRequest request,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            return Ok(await _mapService.ReviewCheckpointChangeRequestAsync(
                changeRequestId,
                staffId.Value,
                request,
                cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("checkpoint-change-requests/{changeRequestId:guid}/image")]
    public async Task<IActionResult> GetCheckpointChangeRequestImage(
        Guid changeRequestId,
        CancellationToken cancellationToken)
    {
        var image = await _mapService.GetCheckpointChangeRequestImageAsync(
            changeRequestId,
            cancellationToken);
        return image is null ? NotFound() : File(image.Bytes, image.ContentType);
    }

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPost("checkpoints/moderation")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<CheckpointResponse>> CreateManagedCheckpoint(
        [FromForm] CreateManagedCheckpointForm form,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            await using var image = form.Image?.OpenReadStream();
            var request = new CreateManagedCheckpointRequest(
                form.CheckpointName,
                form.Description,
                form.Latitude,
                form.Longitude,
                form.RiskLevel,
                form.Status);
            var checkpoint = await _mapService.CreateManagedCheckpointAsync(
                staffId.Value,
                request,
                image,
                form.Image?.FileName,
                form.Image?.ContentType,
                form.Image?.Length ?? 0,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, checkpoint);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize]
    [HttpPut("checkpoints/{checkpointId:guid}")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> UpdateCheckpoint(
        Guid checkpointId,
        [FromForm] UpdateCheckpointForm form,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!CanManageCheckpoints())
            {
                var userId = ResolveSubjectId(AuthConstants.UserLoginType);
                if (userId is null)
                    return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail("A user or map moderator account is required."));
                if (form.Image is not null)
                    return BadRequest(ApiResponse<object>.Fail("Users can only change the checkpoint name and description."));

                var changeRequest = await _mapService.CreateCheckpointChangeRequestAsync(
                    checkpointId,
                    userId.Value,
                    new CreateCheckpointChangeRequest(
                        "update",
                        form.CheckpointName,
                        form.Description,
                        null,
                        null,
                        null),
                    null,
                    null,
                    null,
                    0,
                    cancellationToken);
                return Accepted(changeRequest);
            }

            var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
            if (staffId is null) return Unauthorized();
            await using var image = form.Image?.OpenReadStream();
            var request = new UpdateCheckpointRequest(
                form.CheckpointName,
                form.Description,
                form.Latitude,
                form.Longitude,
                form.RiskLevel,
                form.Status);
            return Ok(await _mapService.UpdateCheckpointAsync(
                checkpointId,
                staffId.Value,
                request,
                image,
                form.Image?.FileName,
                form.Image?.ContentType,
                form.Image?.Length ?? 0,
                cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize]
    [HttpDelete("checkpoints/{checkpointId:guid}")]
    public async Task<IActionResult> DeleteCheckpoint(
        Guid checkpointId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (CanManageCheckpoints())
            {
                return await _mapService.DeleteCheckpointAsync(checkpointId, cancellationToken)
                    ? NoContent()
                    : NotFound();
            }

            var userId = ResolveSubjectId(AuthConstants.UserLoginType);
            if (userId is null)
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail("A user or map moderator account is required."));
            var changeRequest = await _mapService.CreateCheckpointChangeRequestAsync(
                checkpointId,
                userId.Value,
                new CreateCheckpointChangeRequest("delete", null, null, null, null, null),
                null,
                null,
                null,
                0,
                cancellationToken);
            return Accepted(changeRequest);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    private Guid? ResolveSubjectId(string requiredLoginType)
    {
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return string.Equals(loginType, requiredLoginType, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(subject, out var id)
            ? id
            : null;
    }

    private bool CanManageCheckpoints() =>
        User.IsInRole(CheckpointManagerRole);
}

public sealed class CreateCheckpointForm
{
    public Guid ClientRequestId { get; init; }
    public string CheckpointName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public double CurrentLatitude { get; init; }
    public double CurrentLongitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public IFormFile? Image { get; init; }
}

public sealed class CreateManagedCheckpointForm
{
    public string CheckpointName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public IFormFile? Image { get; init; }
}

public sealed class UpdateCheckpointForm
{
    public string CheckpointName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public IFormFile? Image { get; init; }
}
