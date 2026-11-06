using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SOS.BLL.DTOs.SupporterRegistration;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;
namespace SOS.API.Controllers;
[ApiController]
[Authorize]
[Route("api/supporter-registrations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupporterRegistrationController(ISupporterRegistrationService service) : ControllerBase
{
    private Guid? Owner() => (User.IsInRole("Customer") || User.IsInRole("Supporter")) && User.FindFirstValue(AuthConstants.LoginTypeClaim) == "USER"
        && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty ? id : null;
    [Authorize(Roles = "Customer,Supporter")]
    [HttpGet("me")]
    public async Task<IActionResult> Get(CancellationToken ct) {
        if (Owner() is not Guid owner) return Forbid();
        return Ok(ApiResponse<SupporterRegistrationState>.Ok(await service.GetStateAsync(owner, ct)));
    }
    [Authorize(Roles = "Customer,Supporter")]
    [HttpPost]
    [EnableRateLimiting("ekyc")]
    public async Task<IActionResult> Create(CreateSupporterRegistrationRequest request, CancellationToken ct) {
        if (Owner() is not Guid owner) return Forbid();
        var result = await service.CreateAsync(owner, request, ct);
        return StatusCode(201, ApiResponse<SupporterRegistrationResponse>.Ok(result, "Supporter application submitted. Please wait for review."));
    }

    private Guid? StaffId() => User.FindFirstValue(AuthConstants.LoginTypeClaim) == "STAFF" &&
        (User.IsInRole("Administrator") || User.IsInRole("Dispatcher")) && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty ? id : null;
    [HttpGet]
    [Authorize(Roles = "Administrator,Dispatcher")]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) {
        if (StaffId() == null) return Forbid();
        return Ok(ApiResponse<SupporterRegistrationList>.Ok(await service.ListAsync(status, search, page, pageSize, ct)));
    }
    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Customer,Supporter,Administrator,Dispatcher")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct) {
        if (StaffId() != null) return Ok(ApiResponse<SupporterRegistrationDetail>.Ok(await service.DetailAsync(id, null, ct)));
        if (Owner() is not Guid owner) return Forbid();
        return Ok(ApiResponse<SupporterRegistrationDetail>.Ok(await service.DetailAsync(id, owner, ct)));
    }
    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = "Administrator")]
    public Task<IActionResult> Approve(Guid id, CancellationToken ct) => Review(id, true, null, ct);
    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = "Administrator")]
    public Task<IActionResult> Reject(Guid id, ReviewSupporterRegistrationRequest request, CancellationToken ct) => Review(id, false, request.Reason, ct);
    private async Task<IActionResult> Review(Guid id, bool approve, string? reason, CancellationToken ct) {
        if (StaffId() is not Guid admin || !User.IsInRole("Administrator")) return Forbid();
        return Ok(ApiResponse<SupporterRegistrationResponse>.Ok(await service.ReviewAsync(id, admin, approve, reason, ct), approve ? "Application approved. The applicant is now a Supporter." : "Application rejected."));
    }
}
