using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Notifications;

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

    private bool TryGetActor(out Guid actorId, out string loginType)
    {
        var claimValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? string.Empty;
        return Guid.TryParse(claimValue, out actorId)
            && actorId != Guid.Empty
            && loginType is AuthConstants.UserLoginType or AuthConstants.StaffLoginType;
    }
}
