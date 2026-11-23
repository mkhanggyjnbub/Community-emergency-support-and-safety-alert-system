using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Services.Implementations;
using SOS.BLL.DTOs.Evidence;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Supporter")]
[Route("api/[controller]")]
public sealed class EvidenceController : ControllerBase
{
    private const string PinHeader = "X-Evidence-Pin";
    private readonly IEvidenceService _service;
    private readonly EvidencePinRecoveryService _pinRecovery;
    private readonly IWebHostEnvironment _environment;

    public EvidenceController(
        IEvidenceService service,
        EvidencePinRecoveryService pinRecovery,
        IWebHostEnvironment environment)
    {
        _service = service;
        _pinRecovery = pinRecovery;
        _environment = environment;
    }

    [HttpPost("pin/recovery/request")]
    public async Task<ActionResult<ApiResponse<EvidencePinRecoveryChallengeResponse>>> RequestPinRecovery(
        [FromBody] RequestEvidencePinRecoveryRequest request,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        return Ok(ApiResponse<EvidencePinRecoveryChallengeResponse>.Ok(
            await _pinRecovery.RequestAsync(
                request with { UserId = resolved.Value },
                cancellationToken)));
    }

    [HttpPost("pin/recovery/verify")]
    public async Task<ActionResult<ApiResponse<EvidencePinRecoveryVerificationResponse>>> VerifyPinRecovery(
        [FromBody] VerifyEvidencePinRecoveryRequest request,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        return Ok(ApiResponse<EvidencePinRecoveryVerificationResponse>.Ok(
            await _pinRecovery.VerifyOtpAsync(
                request with { UserId = resolved.Value },
                cancellationToken)));
    }

    [HttpPost("pin/recovery/reset")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessStatusResponse>>> ResetPin(
        [FromBody] ResetEvidencePinRequest request,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        return Ok(ApiResponse<EvidenceAccessStatusResponse>.Ok(
            await _pinRecovery.ResetAsync(
                request with { UserId = resolved.Value },
                cancellationToken)));
    }

    [HttpGet("access")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessStatusResponse>>> GetAccess([FromQuery] Guid userId, CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(userId);
        return resolved is null
            ? Unauthorized(ApiResponse<object>.Fail("Unauthorized."))
            : Ok(ApiResponse<EvidenceAccessStatusResponse>.Ok(
                await _service.GetAccessStatusAsync(resolved.Value, cancellationToken)));
    }

    [HttpPost("pin")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessStatusResponse>>> CreatePin([FromBody] CreateEvidencePinRequest request, CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            return Ok(ApiResponse<EvidenceAccessStatusResponse>.Ok(
                await _service.CreatePinAsync(request with { UserId = resolved.Value }, cancellationToken)));
        }
        catch (ArgumentException exception) { return Error(StatusCodes.Status400BadRequest, exception.Message); }
        catch (KeyNotFoundException) { return Error(StatusCodes.Status404NotFound, "User not found."); }
        catch (InvalidOperationException exception) { return Error(StatusCodes.Status409Conflict, exception.Message); }
    }

    [HttpPut("pin")]
    public async Task<ActionResult<ApiResponse<EvidencePinVerificationResponse>>> ChangePin(
        [FromBody] ChangeEvidencePinRequest request,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            var response = await _service.ChangePinAsync(
                request with { UserId = resolved.Value },
                cancellationToken);
            return response.IsValid
                ? Ok(ApiResponse<EvidencePinVerificationResponse>.Ok(response))
                : Unauthorized(ApiResponse<object>.Fail("Current Evidence PIN is invalid."));
        }
        catch (ArgumentException exception) { return Error(StatusCodes.Status400BadRequest, exception.Message); }
        catch (InvalidOperationException exception) { return Error(StatusCodes.Status409Conflict, exception.Message); }
    }

    [HttpPut("access")]
    public async Task<ActionResult<ApiResponse<EvidencePinVerificationResponse>>> SetAccess([FromBody] SetEvidenceAccessRequest request, CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            var response = await _service.SetAccessAsync(request with { UserId = resolved.Value }, cancellationToken);
            return response.IsValid
                ? Ok(ApiResponse<EvidencePinVerificationResponse>.Ok(response))
                : Unauthorized(ApiResponse<object>.Fail("Evidence PIN is invalid."));
        }
        catch (InvalidOperationException exception) { return Error(StatusCodes.Status409Conflict, exception.Message); }
    }

    [HttpPost("verify")]
    public async Task<ActionResult<ApiResponse<EvidencePinVerificationResponse>>> Verify([FromBody] VerifyEvidencePinRequest request, CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        var response = await _service.VerifyPinAsync(request with { UserId = resolved.Value }, cancellationToken);
        return response.IsValid
            ? Ok(ApiResponse<EvidencePinVerificationResponse>.Ok(response))
            : Unauthorized(ApiResponse<object>.Fail("Evidence PIN is invalid."));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<EvidenceUploadResponse>>> Upload(
        [FromForm] EvidenceUploadForm form,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(form.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");

        try
        {
            await using var content = form.File.OpenReadStream();
            var uploaded = await _service.UploadFileAsync(
                resolved.Value,
                form.Pin,
                content,
                form.File.FileName,
                form.File.ContentType,
                form.File.Length,
                cancellationToken);
            var relativeUrl = $"/api/evidence/file/{uploaded.FileName}?userId={resolved.Value}";
            var absoluteUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}{relativeUrl}";
            return Ok(ApiResponse<EvidenceUploadResponse>.Ok(
                new EvidenceUploadResponse(
                    absoluteUrl,
                    uploaded.FileSizeBytes,
                    uploaded.MediaType)));
        }
        catch (ArgumentException exception)
        {
            return Error(StatusCodes.Status400BadRequest, exception.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid.");
        }
        catch (InvalidOperationException exception)
        {
            return Error(StatusCodes.Status502BadGateway, exception.Message);
        }
    }

    [HttpGet("file/{fileName}")]
    public async Task<IActionResult> GetFile(
        string fileName,
        [FromQuery] Guid userId,
        [FromHeader(Name = PinHeader)] string pin,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(userId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        if (!string.Equals(fileName, Path.GetFileName(fileName), StringComparison.Ordinal))
            return Error(StatusCodes.Status400BadRequest, "Invalid evidence file name.");

        try
        {
            var storedFile = await _service.DownloadFileAsync(
                resolved.Value,
                pin,
                fileName,
                cancellationToken);
            return storedFile is null
                ? Error(StatusCodes.Status404NotFound, "Evidence file not found.")
                : File(storedFile.Bytes, storedFile.ContentType);
        }
        catch (ArgumentException)
        {
            return Error(StatusCodes.Status400BadRequest, "Invalid evidence file request.");
        }
        catch (UnauthorizedAccessException)
        {
            return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid.");
        }
        catch (InvalidOperationException)
        {
            return Error(StatusCodes.Status502BadGateway, "Evidence storage is unavailable.");
        }
    }

    [HttpDelete("file/{fileName}")]
    public async Task<IActionResult> DeleteUploadedFile(
        string fileName,
        [FromQuery] Guid userId,
        [FromHeader(Name = PinHeader)] string pin,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(userId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        if (!string.Equals(fileName, Path.GetFileName(fileName), StringComparison.Ordinal))
            return Error(StatusCodes.Status400BadRequest, "Invalid evidence file name.");

        try
        {
            await _service.DeleteUploadedFileAsync(
                resolved.Value,
                pin,
                fileName,
                cancellationToken);
            return NoContent();
        }
        catch (ArgumentException exception) { return Error(StatusCodes.Status400BadRequest, exception.Message); }
        catch (UnauthorizedAccessException) { return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid."); }
        catch (InvalidOperationException exception)
        {
            return Error(StatusCodes.Status409Conflict, exception.Message);
        }
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EvidenceResponse>>>> GetAll(
        [FromQuery] Guid userId,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(userId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            return Ok(ApiResponse<IReadOnlyList<EvidenceResponse>>.Ok(
                await _service.GetAllAsync(resolved.Value, cancellationToken)));
        }
        catch (ArgumentException exception)
        {
            return Error(StatusCodes.Status400BadRequest, exception.Message);
        }
    }

    [HttpGet("{evidenceGroupId:guid}")]
    public async Task<ActionResult<ApiResponse<EvidenceDetailResponse>>> GetDetail(
        Guid evidenceGroupId,
        [FromQuery] Guid userId,
        [FromHeader(Name = PinHeader)] string pin,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(userId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            return Ok(ApiResponse<EvidenceDetailResponse>.Ok(
                await _service.GetDetailAsync(resolved.Value, evidenceGroupId, pin, cancellationToken)));
        }
        catch (UnauthorizedAccessException) { return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid."); }
        catch (KeyNotFoundException) { return Error(StatusCodes.Status404NotFound, "Evidence not found."); }
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<EvidenceResponse>>> Create(
        [FromBody] CreateEvidenceRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!IsIdempotencyKeyValid(request.ClientRequestId, idempotencyKey))
            return BadRequest(ApiResponse<object>.Fail("Invalid idempotency key."));
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            var response = await _service.CreateAsync(request with { UserId = resolved.Value }, cancellationToken);
            return StatusCode(
                StatusCodes.Status201Created,
                ApiResponse<EvidenceResponse>.Ok(response));
        }
        catch (UnauthorizedAccessException) { return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid."); }
        catch (ArgumentException exception) { return Error(StatusCodes.Status400BadRequest, exception.Message); }
    }

    [HttpPut("{evidenceGroupId:guid}")]
    public async Task<ActionResult<ApiResponse<EvidenceResponse>>> Update(
        Guid evidenceGroupId,
        [FromBody] UpdateEvidenceRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!IsIdempotencyKeyValid(request.ClientRequestId, idempotencyKey))
            return BadRequest(ApiResponse<object>.Fail("Invalid idempotency key."));
        var resolved = ResolveUserId(request.UserId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            return Ok(ApiResponse<EvidenceResponse>.Ok(
                await _service.UpdateAsync(
                    evidenceGroupId,
                    request with { UserId = resolved.Value },
                    cancellationToken)));
        }
        catch (UnauthorizedAccessException) { return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid."); }
        catch (KeyNotFoundException) { return Error(StatusCodes.Status404NotFound, "Evidence not found."); }
        catch (ArgumentException exception) { return Error(StatusCodes.Status400BadRequest, exception.Message); }
        catch (InvalidOperationException exception) { return Error(StatusCodes.Status409Conflict, exception.Message); }
    }

    [HttpDelete("{evidenceGroupId:guid}")]
    public async Task<IActionResult> Delete(
        Guid evidenceGroupId,
        [FromQuery] Guid userId,
        [FromHeader(Name = PinHeader)] string pin,
        CancellationToken cancellationToken)
    {
        var resolved = ResolveUserId(userId);
        if (resolved is null) return Error(StatusCodes.Status401Unauthorized, "Unauthorized.");
        try
        {
            return await _service.DeleteAsync(resolved.Value, evidenceGroupId, pin, cancellationToken)
                ? NoContent()
                : Error(StatusCodes.Status404NotFound, "Evidence not found.");
        }
        catch (UnauthorizedAccessException) { return Error(StatusCodes.Status401Unauthorized, "Evidence PIN is invalid."); }
    }

    private Guid? ResolveUserId(Guid requestedUserId)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (Guid.TryParse(claim, out var authenticatedUserId))
            return authenticatedUserId == requestedUserId ? authenticatedUserId : null;
        return _environment.IsDevelopment() && requestedUserId != Guid.Empty ? requestedUserId : null;
    }

    private static bool IsIdempotencyKeyValid(
        Guid clientRequestId,
        string? idempotencyKey) =>
        clientRequestId != Guid.Empty
        && Guid.TryParse(idempotencyKey, out var headerValue)
        && headerValue == clientRequestId;

    private ObjectResult Error(int statusCode, string message) =>
        StatusCode(statusCode, ApiResponse<object>.Fail(message));
}

public sealed class EvidenceUploadForm
{
    public Guid UserId { get; init; }
    public string Pin { get; init; } = string.Empty;
    public IFormFile File { get; init; } = null!;
}
