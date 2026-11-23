using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/statistics/dispatcher/overview")]
[Authorize(Roles = "Dispatcher")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DispatcherStatisticsController(IStatisticsService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Overview([FromQuery] StatisticsRequest request, CancellationToken ct)
    {
        if (User.FindFirst(AuthConstants.LoginTypeClaim)?.Value != AuthConstants.StaffLoginType)
            return Forbid();
        try { return Ok(ApiResponse<StatisticsOverview>.Ok(await service.GetDispatcherOverviewAsync(request, ct))); }
        catch (ArgumentException error) { return BadRequest(ApiResponse<object>.Fail(error.Message)); }
    }
}
