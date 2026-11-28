using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.SystemLogs;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;
namespace SOS.API.Controllers;
[ApiController]
[Route("api/systemlog")]
[Authorize(Roles = "Administrator", Policy = "StaffAccountManagement")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SystemLogController(ISystemLogService logs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(DateTimeOffset? from, DateTimeOffset? to, string? entityType, string? result, string? search, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        Ok(ApiResponse<SystemLogList>.Ok(await logs.ListAsync(from,to,entityType,result,search,page,pageSize,ct)));
}
