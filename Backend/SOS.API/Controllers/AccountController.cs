using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using SOS.BLL.DTOs.Account;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
// [Authorize(Roles = "Administrator")] // Let's keep it open for testing first or apply according to rules. The AGENTS.md doesn't strict this yet, but we will add basic Authorize later.
public sealed class AccountController : ControllerBase
{
    private readonly IAccountService _accountService;

    public AccountController(IAccountService accountService)
    {
        _accountService = accountService;
    }

    [HttpGet]
    [EnableQuery]
    public IQueryable<AccountResponse> GetAccounts([FromQuery] string type = "user")
    {
        return _accountService.GetAccountsQuery(type);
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
    public async Task<ActionResult<ApiResponse<bool>>> UpdateAccountStatus(
        [FromRoute] string code,
        [FromQuery] string type,
        [FromBody] UpdateAccountStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var success = await _accountService.UpdateAccountStatusAsync(code, type, request, cancellationToken);
        if (!success)
        {
            return NotFound(ApiResponse<bool>.Fail("Account not found or update failed."));
        }
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [HttpPut("{code}/credibility-score")]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateCredibilityScore(
        [FromRoute] string code,
        [FromBody] UpdateCredibilityScoreRequest request,
        CancellationToken cancellationToken = default)
    {
        var success = await _accountService.UpdateCredibilityScoreAsync(code, request, cancellationToken);
        if (!success)
        {
            return NotFound(ApiResponse<bool>.Fail("Account not found or update failed."));
        }
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AccountDetailResponse>>> CreateAccount(
        [FromBody] CreateAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _accountService.CreateAccountAsync(request, cancellationToken);
            return Ok(ApiResponse<AccountDetailResponse>.Ok(response));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<AccountDetailResponse>.Fail(ex.Message));
        }
    }
}
