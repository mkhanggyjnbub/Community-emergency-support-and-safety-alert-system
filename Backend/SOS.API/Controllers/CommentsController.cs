using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Policies.Credibility;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Route("api/comments")]
public sealed class CommentsController : ControllerBase
{
    private const string CommentAuthors = "Customer,Supporter";
    private const string CommentDeleters = "Customer,Supporter,MapModerator";
    private readonly ICommentService _commentService;
    private readonly IReportService _reportService;
    private readonly ICredibilityAccessService _credibilityAccessService;

    public CommentsController(
        ICommentService commentService,
        IReportService reportService,
        ICredibilityAccessService credibilityAccessService)
    {
        _commentService = commentService;
        _reportService = reportService;
        _credibilityAccessService = credibilityAccessService;
    }

    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<CommentListResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CommentListResponse>> Get(
        [FromQuery] string targetType,
        [FromQuery] Guid targetId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string sort = "newest",
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _commentService.GetAsync(
                new CommentListRequest(targetType, targetId, page, pageSize, sort),
                ResolveSubjectId(),
                User.FindFirstValue(ClaimTypes.Role),
                cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Map item was not found or is not publicly visible."));
        }
    }

    [Authorize(Roles = CommentAuthors)]
    [HttpPost]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<CommentCreateErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<CommentCreateErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<CommentCreateErrorResponse>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<CommentCreateErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CommentResponse>> Create(
        [FromBody] CreateCommentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        if (userId is null) return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        var requestId = request.ClientRequestId?.ToString("N")
            ?? Request.Headers["Idempotency-Key"].FirstOrDefault()
            ?? Guid.NewGuid().ToString("N");
        var lease = await _credibilityAccessService.CheckAndReserveUsageAsync(
            userId.Value,
            CredibilityFeatureCodes.CommentCreate,
            requestId,
            cancellationToken);
        var domainSaved = false;
        try
        {
            var created = await _commentService.CreateAsync(userId.Value, request, cancellationToken);
            domainSaved = true;
            if (lease.UsageReserved)
                await _credibilityAccessService.CompleteUsageAsync(
                    userId.Value, CredibilityFeatureCodes.CommentCreate, requestId, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, created);
        }
        catch (CommentRateLimitExceededException exception)
        {
            Response.Headers.RetryAfter = exception.RetryAfterSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new CommentCreateErrorResponse(
                    "COMMENT_RATE_LIMIT_EXCEEDED",
                    exception.Message,
                    exception.RetryAfterSeconds));
        }
        catch (DuplicateCommentException exception)
        {
            return Conflict(new CommentCreateErrorResponse("DUPLICATE_COMMENT", exception.Message));
        }
        catch (InvalidCommentInputException exception)
        {
            return BadRequest(new CommentCreateErrorResponse("INVALID_INPUT", exception.Message));
        }
        catch (CommentModerationUnavailableException exception)
        {
            Response.Headers.RetryAfter = "5";
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new CommentCreateErrorResponse("COMMENT_MODERATION_UNAVAILABLE", exception.Message, 5));
        }
        catch (CommentRateLimitUnavailableException exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new CommentCreateErrorResponse("COMMENT_RATE_LIMIT_UNAVAILABLE", exception.Message));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<object>.Fail("Map item was not found or is not publicly visible."));
        }
        finally
        {
            if (!domainSaved && lease.UsageReserved)
                await _credibilityAccessService.ReleaseUsageAsync(
                    userId.Value, CredibilityFeatureCodes.CommentCreate, requestId, CancellationToken.None);
        }
    }

    [Authorize(Roles = CommentDeleters)]
    [HttpDelete("{commentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(
        Guid commentId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DeleteCommentRequest? request,
        CancellationToken cancellationToken)
    {
        var actorId = ResolveSubjectId();
        if (actorId is null) return Unauthorized(ApiResponse<object>.Fail("An authenticated account is required."));
        try
        {
            await _commentService.DeleteAsync(
                commentId,
                actorId.Value,
                User.FindFirstValue(ClaimTypes.Role) ?? string.Empty,
                string.Equals(User.FindFirstValue(AuthConstants.LoginTypeClaim), AuthConstants.StaffLoginType, StringComparison.Ordinal),
                request?.Reason,
                cancellationToken);
            return NoContent();
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [Authorize(Roles = CommentAuthors)]
    [HttpPost("{commentId:guid}/reports")]
    [ProducesResponseType<CommentReportResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CommentReportResponse>> Report(
        Guid commentId,
        [FromBody] ReportCommentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = ResolveSubjectId(AuthConstants.UserLoginType);
        if (userId is null) return Unauthorized(ApiResponse<object>.Fail("A user account is required."));
        try
        {
            var report = await _reportService.CreateCommentReportAsync(
                userId.Value,
                commentId,
                request.Reason,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, report);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiResponse<object>.Fail(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiResponse<object>.Fail(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(exception.Message));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    private Guid? ResolveSubjectId(string? requiredLoginType = null)
    {
        if (requiredLoginType is not null &&
            !string.Equals(User.FindFirstValue(AuthConstants.LoginTypeClaim), requiredLoginType, StringComparison.Ordinal))
            return null;
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    }
}
