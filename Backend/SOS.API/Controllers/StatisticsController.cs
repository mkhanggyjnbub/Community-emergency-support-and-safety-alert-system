using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;
namespace SOS.API.Controllers;

[ApiController]
[Route("api/statistics")]
[Authorize(Roles = "Administrator")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StatisticsController(IStatisticsService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Overview([FromQuery] StatisticsRequest request, CancellationToken ct)
    {
        if (!IsStaff()) return Forbid();
        try { return Ok(ApiResponse<StatisticsOverview>.Ok(await service.GetOverviewAsync(request, ct))); }
        catch (ArgumentException e) { return BadRequest(ApiResponse<object>.Fail(e.Message)); }
    }
    [HttpGet("{kind}")]
    public async Task<IActionResult> Detail(string kind, [FromQuery] StatisticsRequest request, CancellationToken ct)
    {
        if (!IsStaff()) return Forbid();
        try { return Ok(ApiResponse<StatisticsDetail>.Ok(await service.GetDetailAsync(kind, request, ct))); }
        catch (ArgumentException e) { return BadRequest(ApiResponse<object>.Fail(e.Message)); }
        catch (KeyNotFoundException e) { return NotFound(ApiResponse<object>.Fail(e.Message)); }
    }
    private bool IsStaff() => User.FindFirst(AuthConstants.LoginTypeClaim)?.Value == AuthConstants.StaffLoginType;
}
