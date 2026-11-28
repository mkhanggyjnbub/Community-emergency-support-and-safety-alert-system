using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.API.Contracts.Profile;
using SOS.BLL.DTOs.Profile;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;
using SOS.BLL.Validators;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class ProfileController(IProfileService profileService, ProfileAddressCatalog addresses) : ControllerBase
{
    [HttpGet("address-options")]
    public ActionResult<ApiResponse<IReadOnlyList<ProvinceAddressOption>>> GetAddressOptions() =>
        Ok(ApiResponse<IReadOnlyList<ProvinceAddressOption>>.Ok(addresses.Provinces));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ProfileResponse>>> GetProfile(CancellationToken cancellationToken)
    {
        if (!TryIdentity(out var userId, out var type)) return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));
        return Ok(ApiResponse<ProfileResponse>.Ok(await profileService.GetProfileAsync(userId, type, cancellationToken)));
    }
    [HttpPut]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<ProfileResponse>>> UpdateProfile([FromForm] UpdateProfileForm form, CancellationToken cancellationToken)
    {
        if (!TryIdentity(out var userId, out var type)) return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));
        await using var stream = form.Avatar?.OpenReadStream();
        var result = await profileService.UpdateProfileAsync(userId, type, new UpdateProfileRequest
        {
            ClearPhoneNumber = form.ClearPhoneNumber, ClearAddress = form.ClearAddress, ClearDateOfBirth = form.ClearDateOfBirth,
            FullName = form.FullName, PhoneNumber = form.PhoneNumber, Gender = form.Gender,
            DateOfBirth = form.DateOfBirth, Address = form.Address,
            ProvinceCode = form.ProvinceCode, CommuneCode = form.CommuneCode, Avatar = stream,
            AvatarFileName = form.Avatar?.FileName, AvatarSizeBytes = form.Avatar?.Length ?? 0,
            AvatarContentType = form.Avatar?.ContentType
        }, cancellationToken);
        return Ok(ApiResponse<ProfileResponse>.Ok(result));
    }
    [HttpPut("support-availability")]
    [Authorize(Roles = "Supporter")]
    public async Task<ActionResult<ApiResponse<UserProfileResponse>>> UpdateSupportAvailability(
        [FromBody] UpdateSupportAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryIdentity(out var userId, out var type)) return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));
        var result = await profileService.UpdateSupportAvailabilityAsync(
            userId, type, request.IsAvailableForSupport, cancellationToken);
        return Ok(ApiResponse<UserProfileResponse>.Ok(result));
    }
    [HttpPut("support-location")]
    [Authorize(Roles = "Supporter")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateSupportLocation(
        [FromBody] UpdateSupportLocationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryIdentity(out var userId, out var type)) return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));
        await profileService.UpdateSupportLocationAsync(userId, type, request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { }));
    }
    private bool TryIdentity(out Guid id, out string type)
    {
        type = User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? "";
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out id)
            && id != Guid.Empty && type is "USER" or "STAFF";
    }
}
