using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Policies.Credibility;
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
    private const string SafetyVerifierRoles = "Customer,Supporter";
    private const string DangerZoneViewerRoles = "Customer,Supporter,Administrator,Dispatcher,MapModerator";
    private const string MapWriterRoles = "Customer,Supporter,MapModerator";
    private readonly IMapService _mapService;
    private readonly ICredibilityAccessService _credibilityAccessService;

    public MapController(
        IMapService mapService,
        ICredibilityAccessService credibilityAccessService)
    {
        _mapService = mapService;
        _credibilityAccessService = credibilityAccessService;
    }

    [HttpGet("configuration")]
    [ProducesResponseType<MapProviderConfigurationResponse>(StatusCodes.Status200OK)]
    public ActionResult<MapProviderConfigurationResponse> GetConfiguration() =>
        Ok(_mapService.GetProviderConfiguration());

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("ai-analysis/{targetType}/{targetId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<MapAiAnalysisResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MapAiAnalysisResponse>> GetMapAiAnalysis(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _mapService.GetMapAiAnalysisAsync(
                targetType,
                targetId,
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
    }

    [Authorize(Roles = SafetyVerifierRoles)]
    [HttpPost("safety-verifications")]
    [ProducesResponseType<SafetyVerificationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SafetyVerificationResponse>> SubmitSafetyVerification(
        [FromBody] SubmitSafetyVerificationRequest request,
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        if (userId is null) return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        try
        {
            var response = await _mapService.SubmitSafetyVerificationAsync(
                userId.Value,
                request,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, response);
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
            return NotFound(ApiResponse<object>.Fail(
                "This warning is no longer active or available for verification."));
        }
    }

    [Authorize(Roles = SafetyVerifierRoles)]
    [HttpGet("safety-verifications/mine")]
    public async Task<ActionResult<IReadOnlyList<SafetyVerificationTargetResponse>>> GetSubmittedSafetyVerifications(
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        return userId is null
            ? Unauthorized(ApiResponse<object>.Fail("A user account is required."))
            : Ok(await _mapService.GetSubmittedSafetyVerificationsAsync(userId.Value, cancellationToken));
    }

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

    [HttpGet("places/reverse")]
    [ProducesResponseType<MapPlaceDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<MapPlaceDetailResponse>> ReverseGeocode(
        [FromQuery] double latitude,
        [FromQuery] double longitude,
        CancellationToken cancellationToken)
    {
        try
        {
            var place = await _mapService.ReverseGeocodeAsync(
                latitude,
                longitude,
                cancellationToken);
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

    [HttpGet("directions")]
    [ProducesResponseType<MapDirectionsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<MapDirectionsResponse>> GetDirections(
        [FromQuery] double originLatitude,
        [FromQuery] double originLongitude,
        [FromQuery] double destinationLatitude,
        [FromQuery] double destinationLongitude,
        [FromQuery] string profile = "driving",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var route = await _mapService.GetDirectionsAsync(
                new MapDirectionsRequest(
                    originLatitude,
                    originLongitude,
                    destinationLatitude,
                    destinationLongitude,
                    profile),
                cancellationToken);
            return route is null
                ? NotFound(ApiResponse<object>.Fail(
                    "No route was found between the selected locations."))
                : Ok(route);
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

    [HttpGet("safe-directions")]
    [ProducesResponseType<SafeMapDirectionsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SafeMapDirectionsResponse>> GetSafeDirections(
        [FromQuery] double originLatitude,
        [FromQuery] double originLongitude,
        [FromQuery] double destinationLatitude,
        [FromQuery] double destinationLongitude,
        [FromQuery] string profile = "driving",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var route = await _mapService.GetSafeDirectionsAsync(
                new MapDirectionsRequest(
                    originLatitude,
                    originLongitude,
                    destinationLatitude,
                    destinationLongitude,
                    profile),
                cancellationToken);
            return route is null
                ? NotFound(ApiResponse<object>.Fail(
                    "No route was found between the selected locations."))
                : Ok(route);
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

    [Authorize(Roles = SafetyVerifierRoles)]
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

    [Authorize(Roles = SafetyVerifierRoles)]
    [EnableRateLimiting("map-submissions")]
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

        var requestId = form.ClientRequestId.ToString("N");
        var lease = await _credibilityAccessService.CheckAndReserveUsageAsync(
            userId.Value, CredibilityFeatureCodes.CheckpointCreate, requestId, cancellationToken);
        var domainSaved = false;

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
                form.RiskLevel,
                form.Visibility,
                form.ExpiresAt,
                lease.Decision.RequiresReview);
            var checkpoint = await _mapService.CreateCheckpointAsync(
                userId.Value,
                request,
                content,
                form.Image.FileName,
                form.Image.ContentType,
                form.Image.Length,
                cancellationToken);
            domainSaved = true;
            if (lease.UsageReserved)
                await _credibilityAccessService.CompleteUsageAsync(
                    userId.Value, CredibilityFeatureCodes.CheckpointCreate, requestId, cancellationToken);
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
        finally
        {
            if (!domainSaved && lease.UsageReserved)
                await _credibilityAccessService.ReleaseUsageAsync(
                    userId.Value, CredibilityFeatureCodes.CheckpointCreate, requestId, cancellationToken);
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
                form.Status,
                form.Visibility,
                form.ExpiresAt);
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

    [Authorize(Roles = MapWriterRoles)]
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
                var access = await _credibilityAccessService.CheckAsync(
                    userId.Value,
                    CredibilityFeatureCodes.CheckpointUpdate,
                    cancellationToken);
                CredibilityAccessPolicy.EnsureAllowed(access);
                if (form.Image is not null)
                    return BadRequest(ApiResponse<object>.Fail(
                        "Users can change checkpoint details, visibility, and expiry, but cannot replace the photo."));

                var updateRequest = new UpdateCheckpointRequest(
                    form.CheckpointName,
                    form.Description,
                    form.Latitude,
                    form.Longitude,
                    form.RiskLevel,
                    form.Status,
                    form.Visibility,
                    form.ExpiresAt);
                var ownedCheckpoint = (await _mapService.GetOwnedCheckpointsAsync(userId.Value, cancellationToken))
                    .FirstOrDefault(item => item.CheckpointId == checkpointId);
                if (!access.RequiresReview
                    && string.Equals(ownedCheckpoint?.Visibility, "private", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(form.Visibility?.Trim(), "private", StringComparison.OrdinalIgnoreCase))
                    return Ok(await _mapService.UpdateOwnedPrivateCheckpointAsync(
                        checkpointId,
                        userId.Value,
                        updateRequest,
                        cancellationToken));

                var changeRequest = await _mapService.CreateCheckpointChangeRequestAsync(
                    checkpointId,
                    userId.Value,
                    new CreateCheckpointChangeRequest(
                        "update",
                        form.CheckpointName,
                        form.Description,
                        null,
                        null,
                        null,
                        form.Visibility,
                        form.ExpiresAt),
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
                form.Status,
                form.Visibility,
                form.ExpiresAt);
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

    [Authorize(Roles = MapWriterRoles)]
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
            var access = await _credibilityAccessService.CheckAsync(
                userId.Value,
                CredibilityFeatureCodes.CheckpointDelete,
                cancellationToken);
            CredibilityAccessPolicy.EnsureAllowed(access);
            if (!access.RequiresReview && await _mapService.DeleteOwnedPrivateCheckpointAsync(
                    checkpointId, userId.Value, cancellationToken))
                return NoContent();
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

    [HttpGet("dangerous-routes")]
    public async Task<ActionResult<IReadOnlyList<DangerousRouteResponse>>> GetDangerousRoutes(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetDangerousRoutesAsync(false, cancellationToken));

    [Authorize(Roles = SafetyVerifierRoles)]
    [HttpGet("dangerous-routes/mine")]
    public async Task<ActionResult<IReadOnlyList<DangerousRouteResponse>>> GetOwnedDangerousRoutes(
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        return userId is null
            ? Unauthorized(ApiResponse<object>.Fail("A user account is required."))
            : Ok(await _mapService.GetOwnedDangerousRoutesAsync(userId.Value, cancellationToken));
    }

    [HttpGet("dangerous-routes/{routeId:guid}")]
    public async Task<ActionResult<DangerousRouteResponse>> GetDangerousRoute(
        Guid routeId,
        CancellationToken cancellationToken)
    {
        var route = await _mapService.GetDangerousRouteAsync(routeId, false, cancellationToken);
        return route is null ? NotFound() : Ok(route);
    }

    [HttpGet("dangerous-routes/{routeId:guid}/image")]
    public async Task<IActionResult> GetDangerousRouteImage(
        Guid routeId,
        CancellationToken cancellationToken)
    {
        var image = await _mapService.GetDangerousRouteImageAsync(
            routeId,
            CanManageCheckpoints(),
            ResolveSubjectId(AuthConstants.UserLoginType),
            cancellationToken);
        return image is null ? NotFound() : File(image.Bytes, image.ContentType);
    }

    [Authorize(Roles = SafetyVerifierRoles)]
    [EnableRateLimiting("map-submissions")]
    [HttpPost("dangerous-routes")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<DangerousRouteResponse>> CreateDangerousRoute(
        [FromForm] CreateDangerousRouteForm form,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        if (userId is null) return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        if (form.Image is null)
            return BadRequest(ApiResponse<object>.Fail("A dangerous route photo is required."));
        var requestId = string.IsNullOrWhiteSpace(idempotencyKey) ? Guid.NewGuid().ToString("N") : idempotencyKey.Trim();
        var lease = await _credibilityAccessService.CheckAndReserveUsageAsync(
            userId.Value, CredibilityFeatureCodes.DangerousRouteCreate, requestId, cancellationToken);
        var domainSaved = false;
        try
        {
            await using var image = form.Image.OpenReadStream();
            var request = new CreateDangerousRouteRequest(
                form.RouteName,
                form.Description,
                form.StartLatitude,
                form.StartLongitude,
                form.EndLatitude,
                form.EndLongitude,
                form.RiskLevel,
                ParseDangerousRoutePath(form.PathCoordinates),
                form.ExpiresAt,
                form.Visibility,
                Guid.TryParse(requestId, out var clientRequestId) ? clientRequestId : null,
                lease.Decision.RequiresReview);
            var route = await _mapService.CreateDangerousRouteAsync(
                userId.Value,
                request,
                image,
                form.Image.FileName,
                form.Image.ContentType,
                form.Image.Length,
                cancellationToken);
            domainSaved = true;
            if (lease.UsageReserved)
                await _credibilityAccessService.CompleteUsageAsync(
                    userId.Value, CredibilityFeatureCodes.DangerousRouteCreate, requestId, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, route);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        finally
        {
            if (!domainSaved && lease.UsageReserved)
                await _credibilityAccessService.ReleaseUsageAsync(
                    userId.Value, CredibilityFeatureCodes.DangerousRouteCreate, requestId, cancellationToken);
        }
    }

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("dangerous-routes/moderation")]
    public async Task<ActionResult<IReadOnlyList<DangerousRouteResponse>>> GetManagedDangerousRoutes(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetDangerousRoutesAsync(true, cancellationToken));

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPost("dangerous-routes/moderation")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<DangerousRouteResponse>> CreateManagedDangerousRoute(
        [FromForm] CreateManagedDangerousRouteForm form,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            await using var image = form.Image?.OpenReadStream();
            var request = new CreateManagedDangerousRouteRequest(
                form.RouteName,
                form.Description,
                form.StartLatitude,
                form.StartLongitude,
                form.EndLatitude,
                form.EndLongitude,
                form.RiskLevel,
                form.Status,
                ParseDangerousRoutePath(form.PathCoordinates),
                form.ExpiresAt,
                form.Visibility);
            var route = await _mapService.CreateManagedDangerousRouteAsync(
                staffId.Value,
                request,
                image,
                form.Image?.FileName,
                form.Image?.ContentType,
                form.Image?.Length ?? 0,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, route);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize(Roles = MapWriterRoles)]
    [HttpPut("dangerous-routes/{routeId:guid}")]
    public async Task<IActionResult> UpdateDangerousRoute(
        Guid routeId,
        [FromBody] UpdateDangerousRouteRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!CanManageCheckpoints())
            {
                var userId = ResolveSubjectId(AuthConstants.UserLoginType);
                if (userId is null)
                    return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail("A user or map moderator account is required."));
                var access = await _credibilityAccessService.CheckAsync(
                    userId.Value,
                    CredibilityFeatureCodes.DangerousRouteUpdate,
                    cancellationToken);
                CredibilityAccessPolicy.EnsureAllowed(access);
                var ownedRoute = (await _mapService.GetOwnedDangerousRoutesAsync(userId.Value, cancellationToken))
                    .FirstOrDefault(item => item.RouteId == routeId);
                if (!access.RequiresReview
                    && string.Equals(ownedRoute?.Visibility, "private", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(request.Visibility?.Trim(), "private", StringComparison.OrdinalIgnoreCase))
                    return Ok(await _mapService.UpdateOwnedPrivateDangerousRouteAsync(
                        routeId,
                        userId.Value,
                        request,
                        cancellationToken));
                var change = await _mapService.CreateDangerousRouteChangeRequestAsync(
                    routeId,
                    userId.Value,
                    new CreateDangerousRouteChangeRequest(
                        "update", request.RouteName, request.Description,
                        request.StartLatitude, request.StartLongitude,
                        request.EndLatitude, request.EndLongitude, request.RiskLevel,
                        request.PathCoordinates, request.ExpiresAt, request.Visibility),
                    cancellationToken);
                return Accepted(change);
            }

            var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
            if (staffId is null) return Unauthorized();
            return Ok(await _mapService.UpdateDangerousRouteAsync(
                routeId, staffId.Value, request, null, null, null, 0, cancellationToken));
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

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPut("dangerous-routes/{routeId:guid}/moderation")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<DangerousRouteResponse>> UpdateManagedDangerousRoute(
        Guid routeId,
        [FromForm] UpdateManagedDangerousRouteForm form,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            await using var image = form.Image?.OpenReadStream();
            var request = new UpdateDangerousRouteRequest(
                form.RouteName,
                form.Description,
                form.StartLatitude,
                form.StartLongitude,
                form.EndLatitude,
                form.EndLongitude,
                form.RiskLevel,
                form.Status,
                ParseDangerousRoutePath(form.PathCoordinates),
                form.ExpiresAt,
                form.Visibility);
            return Ok(await _mapService.UpdateDangerousRouteAsync(
                routeId,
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
    }

    [Authorize(Roles = MapWriterRoles)]
    [HttpDelete("dangerous-routes/{routeId:guid}")]
    public async Task<IActionResult> DeleteDangerousRoute(Guid routeId, CancellationToken cancellationToken)
    {
        try
        {
            if (CanManageCheckpoints())
                return await _mapService.DeleteDangerousRouteAsync(routeId, cancellationToken) ? NoContent() : NotFound();

            var userId = ResolveSubjectId(AuthConstants.UserLoginType);
            if (userId is null)
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail("A user or map moderator account is required."));
            var access = await _credibilityAccessService.CheckAsync(
                userId.Value,
                CredibilityFeatureCodes.DangerousRouteDelete,
                cancellationToken);
            CredibilityAccessPolicy.EnsureAllowed(access);
            if (!access.RequiresReview && await _mapService.DeleteOwnedPrivateDangerousRouteAsync(
                    routeId, userId.Value, cancellationToken))
                return NoContent();
            var change = await _mapService.CreateDangerousRouteChangeRequestAsync(
                routeId,
                userId.Value,
                new CreateDangerousRouteChangeRequest("delete", null, null, null, null, null, null, null),
                cancellationToken);
            return Accepted(change);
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

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("dangerous-route-change-requests/moderation")]
    public async Task<ActionResult<IReadOnlyList<DangerousRouteChangeRequestResponse>>> GetPendingDangerousRouteChangeRequests(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetPendingDangerousRouteChangeRequestsAsync(cancellationToken));

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("dangerous-route-requests/moderation")]
    public async Task<ActionResult<IReadOnlyList<DangerousRouteModerationRequestResponse>>> GetPendingDangerousRouteModerationRequests(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetPendingDangerousRouteModerationRequestsAsync(cancellationToken));

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPut("dangerous-route-change-requests/{changeRequestId:guid}/review")]
    public async Task<ActionResult<DangerousRouteChangeRequestResponse>> ReviewDangerousRouteChangeRequest(
        Guid changeRequestId,
        [FromBody] ReviewDangerousRouteChangeRequest request,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            return Ok(await _mapService.ReviewDangerousRouteChangeRequestAsync(
                changeRequestId, staffId.Value, request, cancellationToken));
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

    [Authorize(Roles = DangerZoneViewerRoles)]
    [HttpGet("danger-zones")]
    [ProducesResponseType<IReadOnlyList<DangerZoneResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DangerZoneResponse>>> GetDangerZones(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetDangerZonesAsync(false, cancellationToken));

    [Authorize(Roles = DangerZoneViewerRoles)]
    [HttpGet("danger-zones/{zoneId:guid}")]
    [ProducesResponseType<DangerZoneResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DangerZoneResponse>> GetDangerZone(
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        var zone = await _mapService.GetDangerZoneAsync(zoneId, false, cancellationToken);
        return zone is null ? NotFound() : Ok(zone);
    }

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpGet("danger-zones/moderation")]
    public async Task<ActionResult<IReadOnlyList<DangerZoneResponse>>> GetManagedDangerZones(
        CancellationToken cancellationToken) =>
        Ok(await _mapService.GetDangerZonesAsync(true, cancellationToken));

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPost("danger-zones/moderation")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [ProducesResponseType<DangerZoneResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DangerZoneResponse>> CreateDangerZone(
        [FromForm] CreateDangerZoneForm form,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            await using var image = form.Image?.OpenReadStream();
            var request = new CreateDangerZoneRequest(
                form.ZoneName,
                form.Description,
                ParseDangerZoneBoundary(form.Boundary),
                form.RiskLevel,
                form.Status,
                form.ExpiresAt);
            var zone = await _mapService.CreateDangerZoneAsync(
                staffId.Value,
                request,
                image,
                form.Image?.FileName,
                form.Image?.ContentType,
                form.Image?.Length ?? 0,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, zone);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpPut("danger-zones/{zoneId:guid}")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<DangerZoneResponse>> UpdateDangerZone(
        Guid zoneId,
        [FromForm] UpdateDangerZoneForm form,
        CancellationToken cancellationToken)
    {
        var staffId = ResolveSubjectId(AuthConstants.StaffLoginType);
        if (staffId is null) return Unauthorized();
        try
        {
            await using var image = form.Image?.OpenReadStream();
            var request = new UpdateDangerZoneRequest(
                form.ZoneName,
                form.Description,
                ParseDangerZoneBoundary(form.Boundary),
                form.RiskLevel,
                form.Status,
                form.ExpiresAt);
            return Ok(await _mapService.UpdateDangerZoneAsync(
                zoneId,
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
    }

    [Authorize(Roles = CheckpointManagerRole)]
    [HttpDelete("danger-zones/{zoneId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteDangerZone(
        Guid zoneId,
        CancellationToken cancellationToken) =>
        await _mapService.DeleteDangerZoneAsync(zoneId, cancellationToken)
            ? NoContent()
            : NotFound();

    [Authorize(Roles = DangerZoneViewerRoles)]
    [HttpGet("danger-zones/{zoneId:guid}/image")]
    public async Task<IActionResult> GetDangerZoneImage(
        Guid zoneId,
        CancellationToken cancellationToken)
    {
        var image = await _mapService.GetDangerZoneImageAsync(
            zoneId,
            CanManageCheckpoints(),
            cancellationToken);
        return image is null ? NotFound() : File(image.Bytes, image.ContentType);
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

    private static IReadOnlyList<DangerousRoutePoint>? ParseDangerousRoutePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try
        {
            return JsonSerializer.Deserialize<IReadOnlyList<DangerousRoutePoint>>(
                value,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Dangerous route path is invalid.", nameof(value), exception);
        }
    }

    private static IReadOnlyList<DangerZonePoint> ParseDangerZoneBoundary(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Danger zone boundary is required.", nameof(value));
        try
        {
            return JsonSerializer.Deserialize<IReadOnlyList<DangerZonePoint>>(
                value,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Danger zone boundary is invalid.", nameof(value), exception);
        }
    }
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
    public string Visibility { get; init; } = "public";
    public DateTime? ExpiresAt { get; init; }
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
    public string Visibility { get; init; } = "public";
    public DateTime? ExpiresAt { get; init; }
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
    public string Visibility { get; init; } = "public";
    public DateTime? ExpiresAt { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class CreateDangerousRouteForm
{
    public string RouteName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double StartLatitude { get; init; }
    public double StartLongitude { get; init; }
    public double EndLatitude { get; init; }
    public double EndLongitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public DateTime? ExpiresAt { get; init; }
    public string Visibility { get; init; } = "public";
    public string? PathCoordinates { get; init; }
    public IFormFile? Image { get; init; }
}

public class CreateManagedDangerousRouteForm
{
    public string RouteName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public double StartLatitude { get; init; }
    public double StartLongitude { get; init; }
    public double EndLatitude { get; init; }
    public double EndLongitude { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public DateTime? ExpiresAt { get; init; }
    public string Visibility { get; init; } = "public";
    public string? PathCoordinates { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class UpdateManagedDangerousRouteForm : CreateManagedDangerousRouteForm
{
}

public class CreateDangerZoneForm
{
    public string ZoneName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? Boundary { get; init; }
    public string RiskLevel { get; init; } = "unknown";
    public string Status { get; init; } = "pending";
    public DateTime? ExpiresAt { get; init; }
    public IFormFile? Image { get; init; }
}

public sealed class UpdateDangerZoneForm : CreateDangerZoneForm
{
}
