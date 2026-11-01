using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ReportController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [Authorize(Roles = "MapModerator")]
    [HttpGet("comments")]
    public async Task<ActionResult<CommentReportListResponse>> GetCommentReports(
        [FromQuery] Guid? commentId,
        [FromQuery] string status = "pending",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _reportService.GetCommentReportsAsync(
                new CommentReportListRequest(commentId, status, page, pageSize),
                cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize(Roles = "MapModerator")]
    [HttpPatch("{reportId:guid}")]
    public async Task<IActionResult> ReviewCommentReport(
        Guid reportId,
        [FromBody] ReviewCommentReportRequest request,
        CancellationToken cancellationToken)
    {
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (loginType != AuthConstants.StaffLoginType || !Guid.TryParse(subject, out var staffId))
            return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try
        {
            await _reportService.ReviewCommentReportAsync(reportId, staffId, request, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}
