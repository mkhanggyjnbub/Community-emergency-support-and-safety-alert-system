using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Violations;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/violation-records")]
public sealed class ViolationRecordsController : ControllerBase
{
    private readonly IViolationEnforcementService _service;

    public ViolationRecordsController(IViolationEnforcementService service)
    {
        _service = service;
    }

    [HttpPost]
    [Authorize(Roles = "Administrator,Dispatcher")]
    [ProducesResponseType(typeof(ApiResponse<ViolationRecordResponseDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Apply(
        [FromBody] ApplyViolationRequestDto request,
        CancellationToken cancellationToken)
    {
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        if (!Guid.TryParse(idValue, out var staffId) || staffId == Guid.Empty)
        {
            return Unauthorized(ApiResponse<object>.Fail("A valid staff session is required."));
        }

        try
        {
            var result = await _service.ApplyAsync(staffId, role, request, cancellationToken);
            return StatusCode(
                StatusCodes.Status201Created,
                ApiResponse<ViolationRecordResponseDto>.Ok(result, "Violation penalty applied successfully."));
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
