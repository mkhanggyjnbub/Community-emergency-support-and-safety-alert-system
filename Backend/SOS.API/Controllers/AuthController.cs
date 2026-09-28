using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Services.Interfaces;
using System.Security.Claims;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var response = await _authService.LoginAsync(request);
            return Ok(new { success = true, data = response });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var loginType = User.FindFirstValue("LoginType");

            if (string.IsNullOrEmpty(userIdString) || !Guid.TryParse(userIdString, out Guid userId) || string.IsNullOrEmpty(loginType))
            {
                return Unauthorized(new { success = false, message = "Invalid token claims." });
            }

            await _authService.ChangePasswordAsync(userId, loginType, request);
            
            return Ok(new { success = true, message = "Đổi mật khẩu thành công" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            // You can optionally verify that the token provided matches the currently authenticated user's token,
            // but for simplicity, we just revoke the token passed in the request.
            var response = await _authService.LogoutAsync(request);
            
            if (response.Success)
            {
                return Ok(new { success = true, message = response.Message });
            }
            
            return BadRequest(new { success = false, message = response.Message });
        }
        catch (Exception ex)
        {
            if (ex.Message == "Invalid token")
            {
                return Unauthorized(new { success = false, message = ex.Message });
            }
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}
