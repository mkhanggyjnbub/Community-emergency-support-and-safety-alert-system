using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Auth;
using SOS.Shared.Exceptions;
using SOS.Shared.Responses;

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

<<<<<<< HEAD
    [AllowAnonymous]
=======

>>>>>>> origin/develop
    [HttpPost("login")]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _authService.LoginAsync(request, cancellationToken);
            return Ok(ApiResponse<LoginResponse>.Ok(response));
        }
        catch (AuthenticationFailedException)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid username or password."));
        }
        catch (AccountDisabledException)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ApiResponse<object>.Fail("This account is disabled."));
        }
        catch (ArgumentException)
        {
            return BadRequest(ApiResponse<object>.Fail("Invalid login request."));
        }
    }

<<<<<<< HEAD
=======
    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> RefreshToken(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _authService.RefreshTokenAsync(request, cancellationToken);
            return Ok(ApiResponse<LoginResponse>.Ok(response));
        }
        catch (InvalidAuthTokenException)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid or expired refresh token."));
        }
    }

    [Authorize]
    [HttpGet("session")]
    [ProducesResponseType<ApiResponse<SessionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    public ActionResult<ApiResponse<SessionResponse>> Session()
    {
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (!TryGetCurrentIdentity(out var userId, out var loginType)
            || string.IsNullOrWhiteSpace(role))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        return Ok(ApiResponse<SessionResponse>.Ok(new SessionResponse
        {
            UserId = userId,
            LoginType = loginType,
            Role = role
        }));
    }

>>>>>>> origin/develop
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<object>>> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentIdentity(out var userId, out var loginType))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        try
        {
            await _authService.ChangePasswordAsync(
                userId,
                loginType,
                request,
                cancellationToken);
            return Ok(ApiResponse<object>.Ok(new { }, "Password changed successfully."));
        }
        catch (AuthenticationFailedException)
        {
            return Unauthorized(ApiResponse<object>.Fail("The current password is invalid."));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Account not found."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType<ApiResponse<LogoutResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<LogoutResponse>>> Logout(
        [FromBody] LogoutRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentIdentity(out var userId, out var loginType))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        try
        {
            var response = await _authService.LogoutAsync(
                userId,
                loginType,
                request,
                cancellationToken);
            return Ok(ApiResponse<LogoutResponse>.Ok(response, response.Message));
        }
        catch (InvalidAuthTokenException)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid access token."));
        }
        catch (ArgumentException)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));
        }
    }

<<<<<<< HEAD
=======
    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<object>>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var message = await _authService.InitiateRegistrationAsync(request, cancellationToken);
            return Ok(ApiResponse<object>.Ok(new { }, message));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [AllowAnonymous]
    [HttpPost("verify-email")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<object>>> VerifyEmail(
        [FromBody] VerifyOtpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await _authService.VerifyRegistrationOtpAsync(request, cancellationToken);
            return StatusCode(
                StatusCodes.Status201Created, 
                ApiResponse<object>.Ok(new { }, "Registration successful."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

>>>>>>> origin/develop
    private bool TryGetCurrentIdentity(out Guid userId, out string loginType)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? string.Empty;
        return Guid.TryParse(userIdValue, out userId)
            && userId != Guid.Empty
            && !string.IsNullOrWhiteSpace(loginType);
    }
<<<<<<< HEAD
=======

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<object>>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await _authService.InitiateForgotPasswordAsync(request, cancellationToken);
        // We always return OK to prevent email enumeration
        return Ok(ApiResponse<object>.Ok(new { }, "If the email is registered, an OTP has been sent."));
    }

    [AllowAnonymous]
    [HttpPost("verify-forgot-password-otp")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<object>>> VerifyForgotPasswordOtp(
        [FromBody] VerifyForgotPasswordOtpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var token = await _authService.VerifyForgotPasswordOtpAsync(request, cancellationToken);
            return Ok(ApiResponse<object>.Ok(new { ResetToken = token }, "OTP verified successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await _authService.ResetPasswordAsync(request, cancellationToken);
            return Ok(ApiResponse<object>.Ok(new { }, "Password has been reset successfully."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
    }
>>>>>>> origin/develop
}
