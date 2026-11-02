using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Account;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
[Authorize(Policy = "StaffAccountManagement")]
public sealed class AccountController : ControllerBase
{
    private readonly IAccountService _accountService;

    public AccountController(IAccountService accountService)
    {
        _accountService = accountService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AccountListResponse>>> GetAccounts(
        [FromQuery] AccountListRequest request, CancellationToken cancellationToken = default)
    {
        var result = await _accountService.GetAccountsAsync(request, cancellationToken);
        return Ok(ApiResponse<AccountListResponse>.Ok(result));
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<ApiResponse<AccountDetailResponse>>> GetAccountDetail(
        [FromRoute] string code,
        [FromQuery] string type = "user",
        CancellationToken cancellationToken = default)
    {
        var detail = await _accountService.GetAccountDetailAsync(code, type, cancellationToken);
        if (detail == null)
        {
            return NotFound(ApiResponse<AccountDetailResponse>.Fail("Account not found."));
        }

        return Ok(ApiResponse<AccountDetailResponse>.Ok(detail));
    }

    [HttpPut("{code}/basic-info")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateAccountBasicInfo(
        [FromRoute] string code,
        [FromQuery] string type,
        [FromBody] UpdateAccountBasicInfoRequest request,
        CancellationToken cancellationToken = default)
    {
        var success = await _accountService.UpdateAccountBasicInfoAsync(code, type, request, cancellationToken);
        if (!success)
        {
            return NotFound(ApiResponse<bool>.Fail("Account not found or update failed."));
        }
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [HttpPut("{code}/status")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateAccountStatus(
        [FromRoute] string code,
        [FromQuery] string type,
        [FromBody] UpdateAccountStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var actorId))
            return Unauthorized(ApiResponse<bool>.Fail("Invalid token claims."));
        var success = await _accountService.UpdateAccountStatusAsync(code, type, request, cancellationToken, actorId);
        if (!success)
        {
            return NotFound(ApiResponse<bool>.Fail("Account not found or update failed."));
        }
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [HttpPut("{code}/supporter")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<ApiResponse<PromoteSupporterResponse>>> PromoteToSupporter(
        [FromRoute] string code, CancellationToken cancellationToken = default)
    {
        var result = await _accountService.PromoteToSupporterAsync(code, cancellationToken);
        if (result is null) return NotFound(ApiResponse<PromoteSupporterResponse>.Fail("User account not found."));
        return Ok(ApiResponse<PromoteSupporterResponse>.Ok(result,
            result.Changed ? "Customer promoted to Supporter successfully. Please sign in again." : "This account is already a Supporter."));
    }

    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<ApiResponse<AccountDetailResponse>>> CreateAccount(
        [FromBody] CreateAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _accountService.CreateAccountAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetAccountDetail), new { code = response.Code, type = response.AccountType.ToLowerInvariant() },
            ApiResponse<AccountDetailResponse>.Ok(response));
    }
}
