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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/profile/map-creator")]
public sealed class MapCreatorProfileController(IMapCreatorProfileService profiles) : ControllerBase
{
    [HttpGet("{targetType}/{targetId:guid}")]
    public async Task<ActionResult<ApiResponse<SosUserProfileResponse>>> Get(string targetType, Guid targetId,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var actor))
            return Unauthorized();

        var profile = await profiles.GetAsync(targetType, targetId, actor,
            User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? "",
            User.FindFirstValue(ClaimTypes.Role) ?? "", cancellationToken);
        return Ok(ApiResponse<SosUserProfileResponse>.Ok(profile));
    }
}
