using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.API.Contracts.Rescue;
using SOS.BLL.DTOs.Rescue;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Supporter")]
[Route("api/[controller]")]
public sealed class RescueController(IRescueService rescueService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AvailableRescueResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AvailableRescueResponse>>> GetAvailable(
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.GetAvailableAsync(supporterId.Value, cancellationToken));
    }

    [HttpGet("{rescueRequestId:guid}")]
    [ProducesResponseType<RescueDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RescueDetailResponse>> GetDetail(
        Guid rescueRequestId,
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.GetDetailAsync(
            supporterId.Value,
            rescueRequestId,
            cancellationToken));
    }

    [HttpGet("history")]
    [ProducesResponseType<RescueHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<RescueHistoryResponse>> GetHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.GetHistoryAsync(
            supporterId.Value,
            page,
            pageSize,
            cancellationToken));
    }

    [HttpPost("{sosRequestId:guid}/accept")]
    [ProducesResponseType<AcceptRescueResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AcceptRescueResponse>> Accept(
        Guid sosRequestId,
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.AcceptAsync(
            supporterId.Value,
            sosRequestId,
            cancellationToken));
    }

    [HttpPost("{rescueRequestId:guid}/cancel")]
    [ProducesResponseType<CancelRescueResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CancelRescueResponse>> Cancel(
        Guid rescueRequestId,
        [FromBody] CancelRescueRequest request,
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.CancelAsync(
            supporterId.Value,
            rescueRequestId,
            request,
            cancellationToken));
    }

    [HttpPost("{rescueRequestId:guid}/additional-support")]
    [ProducesResponseType<CreateAdditionalRescueResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateAdditionalRescueResponse>> CreateAdditionalRequest(
        Guid rescueRequestId,
        [FromBody] CreateAdditionalRescueRequest request,
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        return Ok(await rescueService.CreateAdditionalRequestAsync(
            supporterId.Value,
            rescueRequestId,
            request,
            cancellationToken));
    }

    [HttpPost("{rescueRequestId:guid}/completion")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    [ProducesResponseType<SubmitRescueCompletionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubmitRescueCompletionResponse>> SubmitCompletion(
        Guid rescueRequestId,
        [FromForm] SubmitRescueCompletionForm form,
        CancellationToken cancellationToken)
    {
        var supporterId = ResolveSupporterId();
        if (supporterId is null) return Unauthorized();
        if (form.Image is null) return BadRequest("A completion image is required.");
        await using var stream = form.Image.OpenReadStream();
        return Ok(await rescueService.SubmitCompletionAsync(
            supporterId.Value,
            rescueRequestId,
            new SubmitRescueCompletionRequest
            {
                Image = stream,
                ImageFileName = form.Image.FileName,
                ImageContentType = form.Image.ContentType,
                ImageSizeBytes = form.Image.Length
            },
            cancellationToken));
    }

    private Guid? ResolveSupporterId()
    {
        if (User.FindFirstValue(AuthConstants.LoginTypeClaim) != AuthConstants.UserLoginType)
            return null;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
