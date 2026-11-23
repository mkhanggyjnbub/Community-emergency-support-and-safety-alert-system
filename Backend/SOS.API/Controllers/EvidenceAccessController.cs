using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SOS.BLL.DTOs.EvidenceAccess;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using SOS.Shared.Responses;

namespace SOS.API.Controllers;

[ApiController]
[Authorize]
[Route("api/evidence-access")]
public sealed class EvidenceAccessController(IEvidenceAccessService service) : ControllerBase
{
    [HttpGet("metadata")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessMetadataResponse>>> Metadata(
        [FromQuery] Guid userId, [FromQuery] Guid? sosId, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessMetadataResponse>.Ok(
            await service.GetMetadataAsync(Actor(AuthConstants.StaffLoginType), userId, sosId, ct)));

    [HttpPost("requests")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessRequestResponse>>> Create(
        [FromBody] CreateEvidenceAccessRequest request, CancellationToken ct)
    {
        var result = await service.CreateRequestAsync(Actor(AuthConstants.StaffLoginType), request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EvidenceAccessRequestResponse>.Ok(result));
    }

    [HttpGet("requests")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EvidenceAccessRequestResponse>>>> Requests(CancellationToken ct)
    {
        var (id, type) = Actor();
        var result = type == AuthConstants.StaffLoginType
            ? await service.GetAdminRequestsAsync(id, ct)
            : await service.GetUserRequestsAsync(id, ct);
        return Ok(ApiResponse<IReadOnlyList<EvidenceAccessRequestResponse>>.Ok(result));
    }

    [HttpGet("requests/{requestId:guid}")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessRequestResponse>>> RequestDetail(Guid requestId, CancellationToken ct)
    {
        var (id, type) = Actor();
        return Ok(ApiResponse<EvidenceAccessRequestResponse>.Ok(
            await service.GetRequestAsync(id, type == AuthConstants.StaffLoginType, requestId, ct)));
    }

    [HttpPost("requests/{requestId:guid}/send-otp")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessOtpResponse>>> SendOtp(Guid requestId, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessOtpResponse>.Ok(
            await service.SendApprovalOtpAsync(Actor(AuthConstants.UserLoginType), requestId, ct)));

    [HttpPost("requests/{requestId:guid}/approve")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessGrantResponse>>> Approve(
        Guid requestId, [FromBody] ApproveEvidenceAccessRequest request, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessGrantResponse>.Ok(
            await service.ApproveAsync(Actor(AuthConstants.UserLoginType), requestId, request, ct)));

    [HttpPost("requests/{requestId:guid}/reject")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<IActionResult> Reject(Guid requestId, CancellationToken ct)
    {
        await service.RejectAsync(Actor(AuthConstants.UserLoginType), requestId, ct);
        return NoContent();
    }

    [HttpGet("grants")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EvidenceAccessGrantResponse>>>> Grants(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<EvidenceAccessGrantResponse>>.Ok(
            await service.GetUserGrantsAsync(Actor(AuthConstants.UserLoginType), ct)));

    [HttpPost("grants/{grantId:guid}/revoke")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<IActionResult> Revoke(Guid grantId, CancellationToken ct)
    {
        await service.RevokeAsync(Actor(AuthConstants.UserLoginType), grantId, ct);
        return NoContent();
    }

    [HttpGet("grants/{grantId:guid}/evidence/{evidenceId:guid}/view")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<GrantedEvidenceResponse>>> View(Guid grantId, Guid evidenceId, CancellationToken ct) =>
        Ok(ApiResponse<GrantedEvidenceResponse>.Ok(
            await service.GetGrantedEvidenceAsync(Actor(AuthConstants.StaffLoginType), grantId, evidenceId, ct)));

    [HttpGet("grants/{grantId:guid}/evidence/{evidenceId:guid}/export-manifest")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<GrantedEvidenceExportManifestResponse>>> ExportManifest(
        Guid grantId, Guid evidenceId, CancellationToken ct) =>
        Ok(ApiResponse<GrantedEvidenceExportManifestResponse>.Ok(
            await service.GetExportManifestAsync(Actor(AuthConstants.StaffLoginType), grantId, evidenceId, ct)));

    [HttpGet("grants/{grantId:guid}/evidence/{evidenceId:guid}/attachments/{attachmentId:guid}/view")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<IActionResult> ViewAttachment(Guid grantId, Guid evidenceId, Guid attachmentId, CancellationToken ct)
    {
        var result = await service.DownloadGrantedAttachmentAsync(
            Actor(AuthConstants.StaffLoginType), grantId, evidenceId, attachmentId, false, ct);
        return File(result.Bytes, result.ContentType);
    }

    [HttpGet("grants/{grantId:guid}/evidence/{evidenceId:guid}/attachments/{attachmentId:guid}/export")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<IActionResult> ExportAttachment(Guid grantId, Guid evidenceId, Guid attachmentId, CancellationToken ct)
    {
        var result = await service.DownloadGrantedAttachmentAsync(
            Actor(AuthConstants.StaffLoginType), grantId, evidenceId, attachmentId, true, ct);
        return File(result.Bytes, result.ContentType, result.FileName);
    }

    private Guid Actor(string requiredType)
    {
        var (id, type) = Actor();
        return type == requiredType ? id : throw new UnauthorizedAccessException("Invalid token claims.");
    }

    private (Guid Id, string Type) Actor()
    {
        var type = User.FindFirstValue(AuthConstants.LoginTypeClaim) ?? string.Empty;
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) && id != Guid.Empty
            && type is AuthConstants.UserLoginType or AuthConstants.StaffLoginType
            ? (id, type)
            : throw new UnauthorizedAccessException("Invalid token claims.");
    }
}
