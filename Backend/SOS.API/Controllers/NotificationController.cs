using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Notifications;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<NotificationResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NotificationResponse>>> GetNotifications(
        CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorId, out var loginType)) return Unauthorized();
        return Ok(await _notificationService.GetUserNotificationsAsync(
            actorId, loginType, cancellationToken));
    }

    [HttpGet("managed/received")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    [ProducesResponseType<NotificationPageResponse<NotificationResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationPageResponse<NotificationResponse>>> SearchReceivedNotifications(
        [FromQuery] ReceivedNotificationQuery query, CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        return Ok(await _notificationService.SearchReceivedNotificationsAsync(
            staffId, query, cancellationToken));
    }

    [HttpGet("managed/created")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    [ProducesResponseType<NotificationPageResponse<CreatedNotificationResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationPageResponse<CreatedNotificationResponse>>> SearchCreatedNotifications(
        [FromQuery] CreatedNotificationQuery query, CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        return Ok(await _notificationService.SearchCreatedNotificationsAsync(
            staffId, query, cancellationToken));
    }

    [HttpGet("{notificationId:guid}")]
    [ProducesResponseType<NotificationDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationDetailResponse>> GetNotificationDetail(
        Guid notificationId, CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorId, out var loginType)) return Unauthorized();
        if (notificationId == Guid.Empty) return BadRequest();
        var detail = await _notificationService.GetNotificationDetailAsync(
            notificationId, actorId, loginType, cancellationToken);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpDelete("{notificationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteNotification(
        Guid notificationId, CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorId, out var loginType)) return Unauthorized();
        if (notificationId == Guid.Empty) return BadRequest();
        await _notificationService.DeleteNotificationAsync(
            notificationId, actorId, loginType, cancellationToken);
        return NoContent();
    }

    [HttpPost("created")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    [ProducesResponseType<CreatedNotificationResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreatedNotificationResponse>> CreateNotification(
        [FromBody] CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        var created = await _notificationService.CreateManagedNotificationAsync(
            staffId, request, cancellationToken);
        return CreatedAtAction(nameof(GetCreatedNotification),
            new { notificationId = created.NotificationId }, created);
    }

    [HttpGet("created")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    public async Task<ActionResult<IReadOnlyList<CreatedNotificationResponse>>> GetCreatedNotifications(
        CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        return Ok(await _notificationService.GetCreatedNotificationsAsync(staffId, cancellationToken));
    }

    [HttpGet("created/{notificationId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    public async Task<ActionResult<CreatedNotificationResponse>> GetCreatedNotification(
        Guid notificationId, CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        if (notificationId == Guid.Empty) return BadRequest();
        var notification = await _notificationService.GetCreatedNotificationAsync(
            notificationId, staffId, cancellationToken);
        return notification is null ? NotFound() : Ok(notification);
    }

    [HttpDelete("created/{notificationId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCreatedNotification(
        Guid notificationId, CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        if (notificationId == Guid.Empty) return BadRequest();
        await _notificationService.DeleteCreatedNotificationAsync(
            notificationId, staffId, cancellationToken);
        return NoContent();
    }

    [HttpPut("created/{notificationId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher")]
    public async Task<ActionResult<CreatedNotificationResponse>> UpdateScheduledNotification(
        Guid notificationId, [FromBody] UpdateScheduledNotificationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetStaff(out var staffId)) return Forbid();
        if (notificationId == Guid.Empty) return BadRequest();
        return Ok(await _notificationService.UpdateScheduledNotificationAsync(
            notificationId, staffId, request, cancellationToken));
    }

    [HttpPut("push-token")]
    [Authorize(Roles = "Customer,Supporter,Administrator,Dispatcher,MapModerator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RegisterPushToken(
        [FromBody] RegisterPushTokenRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorId, out var loginType) ||
            !Guid.TryParse(User.FindFirstValue(AuthConstants.SessionIdClaim), out var sessionId)) return Unauthorized();
        await _notificationService.RegisterPushTokenAsync(
            actorId, loginType, sessionId, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("push-token")]
    [Authorize(Roles = "Customer,Supporter,Administrator,Dispatcher,MapModerator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UnregisterPushToken(CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorId, out var loginType) ||
            !Guid.TryParse(User.FindFirstValue(AuthConstants.SessionIdClaim), out var sessionId)) return Unauthorized();
        await _notificationService.UnregisterPushTokenAsync(actorId, loginType, sessionId, cancellationToken);
        return NoContent();
    }

    private bool TryGetActor(out Guid actorId, out string loginType)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? string.Empty;
        return Guid.TryParse(claimValue, out actorId)
            && actorId != Guid.Empty
            && loginType is AuthConstants.UserLoginType or AuthConstants.StaffLoginType;
    }

    private bool TryGetStaff(out Guid staffId) =>
        TryGetActor(out staffId, out var loginType) && loginType == AuthConstants.StaffLoginType;
}
