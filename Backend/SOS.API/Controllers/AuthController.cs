using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.Exceptions;
using SOS.Shared.Responses;
using Microsoft.AspNetCore.RateLimiting;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }


    [AllowAnonymous]
    [HttpPost("google_user")]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> GoogleUserLogin(
        [FromBody] GoogleUserLoginRequest request, CancellationToken cancellationToken)
    {
        var response = await _authService.GoogleUserLoginAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(response));
    }

    [AllowAnonymous]
    [HttpPost("google_staff")]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> GoogleStaffLogin(
        [FromBody] GoogleStaffLoginRequest request, CancellationToken cancellationToken)
    {
        var response = await _authService.GoogleStaffLoginAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(response));
    }

    [AllowAnonymous]
    [HttpPost("login_user")]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> UserLogin(
        [FromBody] UserLoginRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.UserLoginAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(response));
    }

    [AllowAnonymous]
    [HttpPost("login_staff")]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> StaffLogin(
        [FromBody] StaffLoginRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.StaffLoginAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(response));
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<LoginResponse>>> RefreshToken(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.RefreshTokenAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(response));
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

        await _authService.ChangePasswordAsync(
            userId,
            loginType,
            request,
            cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { }, "Password changed successfully."));
    }

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType<ApiResponse<LogoutResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<LogoutResponse>>> Logout(
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentIdentity(out var userId, out var loginType)
            || !Guid.TryParse(User.FindFirstValue(AuthConstants.SessionIdClaim), out var sessionId))
            return Unauthorized(ApiResponse<object>.Fail("Invalid token claims."));

        var response = await _authService.LogoutAsync(
            userId,
            loginType,
            sessionId,
            cancellationToken);
        return Ok(ApiResponse<LogoutResponse>.Ok(response, response.Message));
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<ApiResponse<RegistrationChallengeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<RegistrationChallengeResponse>>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var challenge = await _authService.InitiateRegistrationAsync(request, cancellationToken);
        return Ok(ApiResponse<RegistrationChallengeResponse>.Ok(challenge, "OTP sent successfully."));
    }

    [AllowAnonymous]
    [HttpPost("verify-email")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<object>>> VerifyEmail(
        [FromBody] VerifyOtpRequest request,
        CancellationToken cancellationToken)
    {
        await _authService.VerifyRegistrationOtpAsync(request, cancellationToken);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<object>.Ok(new { }, "Registration successful."));
    }

    private bool TryGetCurrentIdentity(out Guid userId, out string loginType)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? string.Empty;
        return Guid.TryParse(userIdValue, out userId)
            && userId != Guid.Empty
            && !string.IsNullOrWhiteSpace(loginType);
    }

    [AllowAnonymous]
    [HttpPost("resend-registration-otp")]
    public async Task<ActionResult<ApiResponse<RegistrationChallengeResponse>>> ResendRegistrationOtp(
        [FromBody] ResendRegistrationOtpRequest request, CancellationToken cancellationToken)
    {
        var challenge = await _authService.ResendRegistrationOtpAsync(request, cancellationToken);
        return Ok(ApiResponse<RegistrationChallengeResponse>.Ok(challenge, "OTP sent successfully."));
    }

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
        var token = await _authService.VerifyForgotPasswordOtpAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { ResetToken = token }, "OTP verified successfully."));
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
        await _authService.ResetPasswordAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { }, "Password has been reset successfully."));
    }
}
