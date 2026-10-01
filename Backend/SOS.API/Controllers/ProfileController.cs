using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Contracts.Profile;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ProfileController : ControllerBase
{
    private readonly IProfileService _profileService;

    public ProfileController(IProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpGet]
    [ProducesResponseType<ApiResponse<ProfileResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ProfileResponse>>> GetProfile(CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdString, out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid user identifier."));
        }

        var loginType = User.FindFirstValue("login_type") ?? SOS.Shared.Constants.AuthConstants.UserLoginType;

        try
        {
            var profile = await _profileService.GetProfileAsync(userId, loginType, cancellationToken);
            return Ok(ApiResponse<ProfileResponse>.Ok(profile));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Profile not found."));
        }
    }

    [HttpPut]
    [ProducesResponseType<ApiResponse<ProfileResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ProfileResponse>>> UpdateProfile(
        [FromForm] string? fullName,
        [FromForm] string? phoneNumber,
        [FromForm] IFormFile? avatar,
        CancellationToken cancellationToken)
    {
        var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdString, out var userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid user identifier."));
        }

        var loginType = User.FindFirstValue("login_type") ?? SOS.Shared.Constants.AuthConstants.UserLoginType;

        try
        {
            Stream? avatarStream = null;
            string? avatarFileName = null;
            long avatarSizeBytes = 0;

            if (avatar != null && avatar.Length > 0)
            {
                avatarStream = avatar.OpenReadStream();
                avatarFileName = avatar.FileName;
                avatarSizeBytes = avatar.Length;
            }

            var profile = await _profileService.UpdateProfileAsync(
                userId, loginType, fullName, phoneNumber, avatarStream, avatarFileName, avatarSizeBytes, cancellationToken);
            
            return Ok(ApiResponse<ProfileResponse>.Ok(profile));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Profile not found."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }
}
