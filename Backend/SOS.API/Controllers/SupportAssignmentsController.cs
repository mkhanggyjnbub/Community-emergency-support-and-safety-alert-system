using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;
namespace SOS.API.Controllers;
[ApiController]
[Route("api/support-assignments")]
[Authorize(Roles = "Supporter")]
public sealed class SupportAssignmentsController(ISupporterCoordinationService service) : ControllerBase
{
    private Guid Owner() {
        if (User.FindFirstValue(AuthConstants.LoginTypeClaim) != AuthConstants.UserLoginType || !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) || id == Guid.Empty) throw new UnauthorizedAccessException("Invalid token claims.");
        return id;
    }
    [HttpGet("me")]
    public async Task<IActionResult> Mine(CancellationToken ct) => Ok(ApiResponse<IReadOnlyList<SupportAssignment>>.Ok(await service.AssignmentsAsync(null,Owner(),ct)));
    [HttpPost("{id:guid}/respond")]
    public async Task<IActionResult> Respond(Guid id, RespondAssignmentRequest request, CancellationToken ct) => request.Accept is null ? BadRequest(ApiResponse<object>.Fail("Choose Accept or Decline.")) : Ok(ApiResponse<SupportAssignment>.Ok(await service.RespondAsync(Owner(),id,request.Accept.Value,ct)));
}
