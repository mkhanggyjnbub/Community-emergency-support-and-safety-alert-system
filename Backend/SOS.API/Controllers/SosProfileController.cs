using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/profile/sos")]
public sealed class SosProfileController(ISosProfileService profiles) : ControllerBase
{
    [HttpGet("{sosId:guid}")]
    public async Task<ActionResult<ApiResponse<SosUserProfileResponse>>> Get(Guid sosId,
        [FromQuery] Guid? notificationId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var actor))
            return Unauthorized();
        var result = await profiles.GetAsync(sosId, actor, User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? "",
            User.FindFirstValue(ClaimTypes.Role) ?? "", notificationId, cancellationToken);
        return Ok(ApiResponse<SosUserProfileResponse>.Ok(result));
    }
}
