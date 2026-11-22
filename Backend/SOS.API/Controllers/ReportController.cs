using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Exceptions;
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

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet("subjects")]
    public async Task<IActionResult> GetSubjects([FromQuery] ReportSubjectsRequest request, CancellationToken cancellationToken)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null) return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try { return Ok(ApiResponse<ReportSubjectsResponse>.Ok(await _reportService.GetSubjectsAsync(request, cancellationToken))); }
        catch (ArgumentException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet("subjects/{accountType}/{subjectId:guid}")]
    public async Task<IActionResult> GetSubjectReports(string accountType, Guid subjectId, [FromQuery] SubjectReportsRequest request, CancellationToken cancellationToken)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null) return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try { return Ok(ApiResponse<ReportListResponse>.Ok(await _reportService.GetSubjectReportsAsync(accountType, subjectId, request, cancellationToken))); }
        catch (ArgumentException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet]
    [ProducesResponseType<ApiResponse<ReportListResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] ReportListRequest request, CancellationToken cancellationToken)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null)
            return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try
        {
            return Ok(ApiResponse<ReportListResponse>.Ok(await _reportService.GetAsync(request, cancellationToken)));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize(Roles = "Customer,Supporter")]
    [HttpGet("submission-access")]
    public async Task<IActionResult> GetSubmissionAccess(CancellationToken cancellationToken)
    {
        var reporter = ResolveSubject(AuthConstants.UserLoginType);
        if (reporter is null)
            return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        try
        {
            return Ok(ApiResponse<ReportSubmissionAccessResponse>.Ok(
                await _reportService.GetSubmissionAccessAsync(reporter.Value, cancellationToken),
                "Report submission access retrieved successfully."));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
    }

    [Authorize(Roles = "Customer,Supporter")]
    [HttpPost("submit")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Submit([FromForm] SOS.API.Contracts.Reports.CreateReportForm form, CancellationToken cancellationToken)
    {
        await using var stream = form.Image?.OpenReadStream();
        return await Create(new CreateReportRequest(form.TargetType, form.TargetId, form.Reason)
        {
            BehaviorId = form.BehaviorId, Image = stream, ImageFileName = form.Image?.FileName,
            ImageContentType = form.Image?.ContentType, ImageSizeBytes = form.Image?.Length ?? 0,
            ClientRequestId = form.ClientRequestId
        }, cancellationToken);
    }

    [Authorize(Roles = "Customer,Supporter")]
    [HttpPost]
    [ProducesResponseType<ApiResponse<CreatedReportResponse>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateReportRequest request, CancellationToken cancellationToken)
    {
        var reporter = ResolveSubject(AuthConstants.UserLoginType);
        if (reporter is null) return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        if (request.BehaviorId is null || request.BehaviorId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("Select a violation behavior before submitting your report."));
        if (request.ClientRequestId is null
            && Guid.TryParse(Request.Headers["Idempotency-Key"].FirstOrDefault(), out var headerRequestId))
            request = request with { ClientRequestId = headerRequestId };
        try
        {
            var result = await _reportService.CreateAsync(reporter.Value, request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, ApiResponse<CreatedReportResponse>.Ok(result,
                "Your report has been submitted and is pending review."));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiResponse<object>.Fail(exception.Message));
        }
    }

    private Guid? ResolveSubject(string loginType)
    {
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return User.FindFirstValue(AuthConstants.LoginTypeClaim) == loginType
            && Guid.TryParse(subject, out var id) && id != Guid.Empty ? id : null;
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet("{reportId:guid}")]
    [ProducesResponseType<ApiResponse<ReportDetailResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid reportId, CancellationToken cancellationToken)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null)
            return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try
        {
            var detail = await _reportService.GetByIdAsync(reportId, cancellationToken);
            return Ok(ApiResponse<ReportDetailResponse>.Ok(detail));
        }
        catch (ArgumentException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
        catch (KeyNotFoundException exception) { return NotFound(ApiResponse<object>.Fail(exception.Message)); }
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet("{reportId:guid}/target")]
    public async Task<IActionResult> GetTarget(Guid reportId, CancellationToken cancellationToken)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null) return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try { return Ok(ApiResponse<ReportTargetResponse>.Ok(await _reportService.GetTargetAsync(reportId, cancellationToken))); }
        catch (ArgumentException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
        catch (KeyNotFoundException exception) { return NotFound(ApiResponse<object>.Fail(exception.Message)); }
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet("{reportId:guid}/profiles/{participant}")]
    public async Task<IActionResult> GetParticipantProfile(Guid reportId, string participant, CancellationToken cancellationToken)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null) return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try { return Ok(ApiResponse<ReportParticipantProfileResponse>.Ok(await _reportService.GetParticipantProfileAsync(reportId, participant, cancellationToken))); }
        catch (ArgumentException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
        catch (KeyNotFoundException exception) { return NotFound(ApiResponse<object>.Fail(exception.Message)); }
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpPatch("{reportId:guid}/status")]
    [ProducesResponseType<ApiResponse<UpdatedReportStatusResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateStatus(Guid reportId, [FromBody] UpdateReportStatusRequest request,
        CancellationToken cancellationToken)
    {
        var reviewer = ResolveSubject(AuthConstants.StaffLoginType);
        if (reviewer is null) return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try
        {
            return Ok(ApiResponse<UpdatedReportStatusResponse>.Ok(
                await _reportService.UpdateStatusAsync(reportId, reviewer.Value, request, cancellationToken),
                "Report status updated successfully."));
        }
        catch (ArgumentException exception) { return BadRequest(ApiResponse<object>.Fail(exception.Message)); }
        catch (KeyNotFoundException exception) { return NotFound(ApiResponse<object>.Fail(exception.Message)); }
        catch (ConflictException exception) { return Conflict(ApiResponse<object>.Fail(exception.Message)); }
    }

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpGet("comments")]
    public async Task<ActionResult<CommentReportListResponse>> GetCommentReports(
        [FromQuery] Guid? commentId,
        [FromQuery] string status = "pending",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (ResolveSubject(AuthConstants.StaffLoginType) is null)
            return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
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

    [Authorize(Roles = "Administrator,Dispatcher,MapModerator")]
    [HttpPatch("{reportId:guid}")]
    public async Task<IActionResult> ReviewCommentReport(
        Guid reportId,
        [FromBody] ReviewCommentReportRequest request,
        CancellationToken cancellationToken)
    {
        var loginType = User.FindFirstValue(AuthConstants.LoginTypeClaim);
        var subject = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (loginType != AuthConstants.StaffLoginType || !Guid.TryParse(subject, out var staffId) || staffId == Guid.Empty)
            return Unauthorized(ApiResponse<object>.Fail("A staff account is required."));
        try
        {
            await _reportService.ReviewCommentReportAsync(reportId, staffId, request, cancellationToken);
            return NoContent();
        }
        catch (ConflictException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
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
