using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.SafetyCircles;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Supporter")]
[Route("api/SafetyCircle")]
public sealed class SafetyCircleLiveLocationController : ControllerBase
{
    private readonly ILiveLocationService _locations;

    public SafetyCircleLiveLocationController(ILiveLocationService locations) => _locations = locations;

    [HttpGet("live-locations")]
    public async Task<IActionResult> GetCurrent([FromQuery] Guid? circleId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        return Ok(await _locations.GetCurrentAsync(userId, circleId, cancellationToken));
    }

    [HttpGet("live-location/me")]
    public async Task<IActionResult> GetMyStatus()
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        return Ok(await _locations.GetStatusAsync(userId));
    }

    [HttpPost("live-location")]
    public async Task<IActionResult> Start([FromBody] StartLiveLocationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { return Ok(await _locations.StartAsync(userId, request, cancellationToken)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("live-location")]
    public async Task<IActionResult> Update([FromBody] UpdateLiveLocationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { return Ok(await _locations.UpdateAsync(userId, request, cancellationToken)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException error) { return Conflict(new { message = error.Message }); }
    }

    [HttpDelete("live-location")]
    public async Task<IActionResult> Stop(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { await _locations.StopAsync(userId, cancellationToken); return NoContent(); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
    }

    [HttpPatch("{circleId:guid}/location-consent")]
    public async Task<IActionResult> UpdateConsent(Guid circleId,
        [FromBody] UpdateLocationConsentRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        try { return Ok(await _locations.UpdateConsentAsync(userId, circleId, request.Consent, cancellationToken)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    private bool TryGetUserId(out Guid userId)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out userId) && userId != Guid.Empty;
    }
}
