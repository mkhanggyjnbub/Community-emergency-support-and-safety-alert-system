using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Contracts.Accounts;
using SOS.Shared.Contracts.Users;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.AdministratorStaff)]
[Route("api/[controller]")]
public sealed class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<UserAccountResponse>>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<UserAccountResponse>>>> GetAll(
        CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<UserAccountResponse>>.Ok(
            await _userService.GetAllAsync(cancellationToken)));

    [HttpGet("{userId:guid}")]
    [ProducesResponseType<ApiResponse<UserAccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserAccountResponse>>> GetById(
        Guid userId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(ApiResponse<UserAccountResponse>.Ok(
                await _userService.GetByIdAsync(userId, cancellationToken)));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("User not found."));
        }
    }

    [HttpPatch("{userId:guid}/status")]
    [ProducesResponseType<ApiResponse<UserAccountResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UserAccountResponse>>> UpdateStatus(
        Guid userId,
        [FromBody] UpdateAccountStatusRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(ApiResponse<UserAccountResponse>.Ok(
                await _userService.UpdateStatusAsync(userId, request.Status, cancellationToken),
                "User status updated successfully."));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("User not found."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }
}
