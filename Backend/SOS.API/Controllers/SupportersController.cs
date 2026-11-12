using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;
namespace SOS.API.Controllers;
[ApiController]
[Route("api/supporters")]
[Authorize(Roles = "Dispatcher")]
public sealed class SupportersController(ISupporterCoordinationService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? search, string? status, bool? available, int page = 1, int pageSize = 20, CancellationToken ct = default) => Ok(ApiResponse<SupporterList>.Ok(await service.ListAsync(search,status,available,page,pageSize,ct)));
    [HttpGet("nearby")]
    public async Task<IActionResult> Nearby(double? latitude, double? longitude, double radiusKm, Guid? sosRequestId, CancellationToken ct) => Ok(ApiResponse<IReadOnlyList<NearbySupporter>>.Ok(await service.NearbyAsync(latitude ?? double.NaN,longitude ?? double.NaN,radiusKm,sosRequestId,ct)));
    [HttpGet("active-sos")]
    public async Task<IActionResult> ActiveSos(CancellationToken ct) => Ok(ApiResponse<IReadOnlyList<CoordinationSos>>.Ok(await service.ActiveSosAsync(ct)));
    [HttpGet("assignments")]
    public async Task<IActionResult> Assignments(Guid sosRequestId, CancellationToken ct) => Ok(ApiResponse<IReadOnlyList<SupportAssignment>>.Ok(await service.AssignmentsAsync(sosRequestId,null,ct)));
    [HttpPost("assignments")]
    public async Task<IActionResult> Assign(AssignSupporterRequest request, CancellationToken ct) => Ok(ApiResponse<SupportAssignment>.Ok(await service.AssignAsync(Actor(AuthConstants.StaffLoginType),request,ct)));
    private Guid Actor(string type) {
        if (User.FindFirstValue(AuthConstants.LoginTypeClaim) != type || !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) || id == Guid.Empty) throw new UnauthorizedAccessException("Invalid token claims.");
        return id;
    }
}
