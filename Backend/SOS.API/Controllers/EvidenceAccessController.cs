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
    [HttpGet("send/metadata")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessMetadataResponse>>> SendMetadata(
        [FromQuery] Guid userId, [FromQuery] Guid? sosId, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessMetadataResponse>.Ok(
            await service.GetSendEvidenceAccessMetadataAsync(Actor(AuthConstants.StaffLoginType), userId, sosId, ct)));

    [HttpPost("send")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessRequestResponse>>> Send(
        [FromBody] SendEvidenceAccessRequest request, CancellationToken ct)
    {
        var result = await service.SendEvidenceAccessAsync(Actor(AuthConstants.StaffLoginType), request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EvidenceAccessRequestResponse>.Ok(result));
    }

    [HttpGet("accesses")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EvidenceAccessRequestResponse>>>> ViewAccesses(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<EvidenceAccessRequestResponse>>.Ok(
            await service.ViewEvidenceAccessesAsync(Actor(AuthConstants.StaffLoginType), ct)));

    [HttpGet("reviews")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EvidenceAccessRequestResponse>>>> Reviews(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<EvidenceAccessRequestResponse>>.Ok(
            await service.GetEvidenceAccessReviewsAsync(Actor(AuthConstants.UserLoginType), ct)));

    [HttpGet("reviews/{requestId:guid}")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessRequestResponse>>> ReviewDetail(Guid requestId, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessRequestResponse>.Ok(
            await service.GetEvidenceAccessReviewAsync(Actor(AuthConstants.UserLoginType), requestId, ct)));

    [HttpPost("reviews/{requestId:guid}/otp")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessOtpResponse>>> IssueReviewOtp(Guid requestId, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessOtpResponse>.Ok(
            await service.IssueEvidenceAccessReviewOtpAsync(Actor(AuthConstants.UserLoginType), requestId, ct)));

    [HttpPost("reviews/{requestId:guid}/approve")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<EvidenceAccessGrantResponse>>> ApproveReview(
        Guid requestId, [FromBody] ApproveEvidenceAccessRequest request, CancellationToken ct) =>
        Ok(ApiResponse<EvidenceAccessGrantResponse>.Ok(
            await service.ApproveEvidenceAccessReviewAsync(Actor(AuthConstants.UserLoginType), requestId, request, ct)));

    [HttpPost("reviews/{requestId:guid}/reject")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<IActionResult> RejectReview(Guid requestId, CancellationToken ct)
    {
        await service.RejectEvidenceAccessReviewAsync(Actor(AuthConstants.UserLoginType), requestId, ct);
        return NoContent();
    }

    [HttpGet("reviews/grants")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EvidenceAccessGrantResponse>>>> ReviewedGrants(CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<EvidenceAccessGrantResponse>>.Ok(
            await service.GetReviewedEvidenceAccessGrantsAsync(Actor(AuthConstants.UserLoginType), ct)));

    [HttpPost("reviews/grants/{grantId:guid}/revoke")]
    [Authorize(Roles = "Customer,Supporter")]
    public async Task<IActionResult> RevokeReviewedGrant(Guid grantId, CancellationToken ct)
    {
        await service.RevokeEvidenceAccessReviewAsync(Actor(AuthConstants.UserLoginType), grantId, ct);
        return NoContent();
    }

    [HttpGet("accesses/{grantId:guid}/evidence/{evidenceId:guid}")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<GrantedEvidenceResponse>>> ViewAccess(Guid grantId, Guid evidenceId, CancellationToken ct) =>
        Ok(ApiResponse<GrantedEvidenceResponse>.Ok(
            await service.ViewEvidenceAccessAsync(Actor(AuthConstants.StaffLoginType), grantId, evidenceId, ct)));

    [HttpGet("exports/{grantId:guid}/evidence/{evidenceId:guid}/manifest")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<ActionResult<ApiResponse<GrantedEvidenceExportManifestResponse>>> ExportManifest(
        Guid grantId, Guid evidenceId, CancellationToken ct) =>
        Ok(ApiResponse<GrantedEvidenceExportManifestResponse>.Ok(
            await service.GetEvidenceAccessExportManifestAsync(Actor(AuthConstants.StaffLoginType), grantId, evidenceId, ct)));

    [HttpGet("exports/{grantId:guid}")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<IActionResult> ExportAccess(Guid grantId, CancellationToken ct)
    {
        var result = await service.ExportEvidenceAccessAsync(Actor(AuthConstants.StaffLoginType), grantId, ct);
        return File(result.Bytes, result.ContentType, result.FileName);
    }

    [HttpGet("accesses/{grantId:guid}/evidence/{evidenceId:guid}/attachments/{attachmentId:guid}")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<IActionResult> ViewAttachment(Guid grantId, Guid evidenceId, Guid attachmentId, CancellationToken ct)
    {
        var result = await service.DownloadEvidenceAccessAttachmentAsync(
            Actor(AuthConstants.StaffLoginType), grantId, evidenceId, attachmentId, false, ct);
        return File(result.Bytes, result.ContentType);
    }

    [HttpGet("exports/{grantId:guid}/evidence/{evidenceId:guid}/attachments/{attachmentId:guid}")]
    [Authorize(Policy = "RequestEvidenceAccess")]
    public async Task<IActionResult> ExportAttachment(Guid grantId, Guid evidenceId, Guid attachmentId, CancellationToken ct)
    {
        var result = await service.DownloadEvidenceAccessAttachmentAsync(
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
