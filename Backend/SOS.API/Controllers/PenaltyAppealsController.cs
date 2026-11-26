using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Violations;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Implementations;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/penalty-appeals")]
public sealed class PenaltyAppealsController(PenaltyAppealService service) : ControllerBase
{
    private const string UserRoles = "Customer,Supporter";
    private const string StaffRoles = "Administrator,Dispatcher,MapModerator";

    [HttpGet("mine")]
    [Authorize(Roles = UserRoles)]
    public Task<IActionResult> Mine([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        ExecuteAsync(false, (id, _) => service.ListAsync(id, null, null, null, null, null, page, pageSize, ct));

    [HttpGet("mine/{id:guid}")]
    [Authorize(Roles = UserRoles)]
    public Task<IActionResult> MineDetail(Guid id, CancellationToken ct) =>
        ExecuteAsync(false, (actor, _) => service.GetAsync(id, actor, null, ct));

    [HttpPost("mine/{id:guid}")]
    [Authorize(Roles = UserRoles)]
    public Task<IActionResult> Submit(Guid id, SubmitPenaltyAppealRequest request, CancellationToken ct) =>
        ExecuteAsync(false, (actor, _) => service.SubmitAsync(id, actor, request, ct));

    [HttpGet("staff")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> List([FromQuery] string? status, [FromQuery] string? scope,
        [FromQuery] string? severity, [FromQuery] string? search, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        ExecuteAsync(true, (_, role) => service.ListAsync(null, role, status, scope, severity, search, page, pageSize, ct));

    [HttpGet("staff/{id:guid}")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> Detail(Guid id, CancellationToken ct) =>
        ExecuteAsync(true, (_, role) => service.GetAsync(id, null, role, ct));

    [HttpPatch("staff/{id:guid}")]
    [Authorize(Roles = StaffRoles)]
    public Task<IActionResult> Review(Guid id, ReviewPenaltyAppealRequest request, CancellationToken ct) =>
        ExecuteAsync(true, (actor, role) => service.ReviewAsync(id, actor, role, request, ct));

    private async Task<IActionResult> ExecuteAsync<T>(bool staff, Func<Guid, string, Task<T>> operation)
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var role = User.FindFirstValue(ClaimTypes.Role);
        var loginType = staff ? AuthConstants.StaffLoginType : AuthConstants.UserLoginType;
        if (!Guid.TryParse(idClaim, out var actor) || actor == Guid.Empty || role is null ||
            User.FindFirstValue(AuthConstants.LoginTypeClaim) != loginType)
            return Unauthorized(ApiResponse<object>.Fail("A matching authenticated session is required."));

        try { return Ok(ApiResponse<T>.Ok(await operation(actor, role))); }
        catch (RequestValidationException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
        catch (KeyNotFoundException exception) { return NotFound(ApiResponse<object>.Fail(exception.Message)); }
        catch (InvalidOperationException exception) { return Conflict(ApiResponse<object>.Fail(exception.Message)); }
    }
}
