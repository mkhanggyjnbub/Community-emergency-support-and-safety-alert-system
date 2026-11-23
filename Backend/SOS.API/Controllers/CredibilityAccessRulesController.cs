using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Administrator")]
[Route("api/admin/credibility-access-rules")]
public sealed class CredibilityAccessRulesController(ICredibilityAccessRuleService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        if (!TryStaffId(out var staffId)) return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        return Ok(ApiResponse<IReadOnlyList<CredibilityAccessRuleDto>>.Ok(
            await service.GetAllAsync(staffId, cancellationToken)));
    }

    [HttpGet("{ruleId:guid}")]
    public async Task<IActionResult> GetById(Guid ruleId, CancellationToken cancellationToken)
    {
        if (!TryStaffId(out var staffId)) return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        return Ok(ApiResponse<CredibilityAccessRuleDto>.Ok(
            await service.GetByIdAsync(ruleId, staffId, cancellationToken)));
    }

    [HttpGet("{ruleId:guid}/history")]
    public async Task<IActionResult> GetHistory(Guid ruleId, CancellationToken cancellationToken)
    {
        if (!TryStaffId(out var staffId)) return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        return Ok(ApiResponse<IReadOnlyList<CredibilityAccessRuleHistoryDto>>.Ok(
            await service.GetHistoryAsync(ruleId, staffId, cancellationToken)));
    }

    [HttpPut("{ruleId:guid}")]
    public async Task<IActionResult> Update(Guid ruleId, UpdateCredibilityAccessRuleRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryStaffId(out var staffId)) return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        var result = await service.UpdateAsync(ruleId, staffId, request, cancellationToken);
        return Ok(ApiResponse<UpdateCredibilityAccessRuleResponse>.Ok(result,
            result.Changed
                ? "Rule saved and the policy notification was queued."
                : "No policy values changed; no notification was created."));
    }

    private bool TryStaffId(out Guid staffId)
    {
        staffId = Guid.Empty;
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return string.Equals(User.FindFirstValue(AuthConstants.LoginTypeClaim), AuthConstants.StaffLoginType,
                StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(subject, out staffId) && staffId != Guid.Empty;
    }
}
