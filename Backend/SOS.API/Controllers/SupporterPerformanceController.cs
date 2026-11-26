using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.SupporterPerformance;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/supporter-performance")]
public sealed class SupporterPerformanceController(ISupporterPerformanceService service) : ControllerBase
{
    [HttpGet("points")]
    [Authorize(Roles = "Customer,Supporter,Dispatcher,Administrator")]
    public Task<IActionResult> GetSupportPoints([FromQuery] Guid? targetUserId, CancellationToken cancellationToken) =>
        ExecuteAsync((id, role) => service.GetSupportPointsAsync(id, role, targetUserId, cancellationToken));

    [HttpGet]
    [Authorize(Roles = "Customer,Supporter,MapModerator,Dispatcher,Administrator")]
    public Task<IActionResult> GetPerformance([FromQuery] Guid? targetUserId, CancellationToken cancellationToken) =>
        ExecuteAsync((id, role) => service.GetPerformanceAsync(id, role, targetUserId, cancellationToken));

    [HttpGet("history")]
    [Authorize(Roles = "Customer,Supporter,Dispatcher,Administrator")]
    public Task<IActionResult> GetHistory(
        [FromQuery] Guid? targetUserId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync((id, role) => service.GetHistoryAsync(id, role, targetUserId, pageNumber, pageSize, cancellationToken));

    [HttpPost("points")]
    [Authorize(Roles = "Administrator")]
    public Task<IActionResult> UpdateSupportPoints(
        [FromBody] UpdateSupportPointsRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync((id, role) => service.UpdatePointsAsync(id, role, request, cancellationToken));

    [HttpPost("restore-requests")]
    [Authorize(Roles = "Customer,Supporter")]
    public Task<IActionResult> CreateRestoreRequest(
        [FromBody] CreateSupportPointRestoreRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync((id, role) => service.CreateRestoreRequestAsync(id, role, request, cancellationToken), created: true);

    [HttpGet("restore-requests")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    public Task<IActionResult> GetRestoreRequests(
        [FromQuery] Guid? requesterUserId,
        [FromQuery] string? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync((_, role) => service.GetRestoreRequestsAsync(
            role,
            new SupportPointRestoreRequestListRequestDto(
                requesterUserId,
                status,
                pageNumber,
                pageSize),
            cancellationToken), requireStaff: true);

    [HttpGet("restore-requests/{restoreRequestId:guid}")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    public Task<IActionResult> GetRestoreRequestById(
        [FromRoute] Guid restoreRequestId,
        CancellationToken cancellationToken) =>
        ExecuteAsync((_, role) => service.GetRestoreRequestByIdAsync(
            role,
            restoreRequestId,
            cancellationToken), requireStaff: true);

    [HttpPost("restore-requests/{restoreRequestId:guid}/review")]
    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    public Task<IActionResult> ReviewRestoreRequest(
        [FromRoute] Guid restoreRequestId,
        [FromBody] ReviewSupportPointRestoreRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync((id, role) => service.ReviewRestoreRequestAsync(
            id,
            role,
            restoreRequestId,
            request,
            cancellationToken), requireStaff: true);

    private async Task<IActionResult> ExecuteAsync<T>(
        Func<Guid, string, Task<T>> operation,
        bool created = false,
        bool requireStaff = false)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        if (!Guid.TryParse(idValue, out var actorId) || actorId == Guid.Empty || string.IsNullOrWhiteSpace(role))
            return Unauthorized(ApiResponse<object>.Fail("A valid authenticated user is required."));
        if (requireStaff && User.FindFirstValue(SOS.Shared.Constants.AuthConstants.LoginTypeClaim) != SOS.Shared.Constants.AuthConstants.StaffLoginType)
            return Unauthorized(ApiResponse<object>.Fail("A staff session is required."));
        try
        {
            var result = await operation(actorId, role);
            var response = ApiResponse<T>.Ok(result, "Supporter performance request completed successfully.");
            return created ? StatusCode(StatusCodes.Status201Created, response) : Ok(response);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
    }
}
