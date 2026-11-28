using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SOS.API.Contracts.Ekyc;
using SOS.BLL.DTOs.Ekyc;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Ekyc;
using SOS.Shared.Constants;
using SOS.Shared.Responses;
namespace SOS.API.Controllers;
[ApiController]
[SOS.API.Configurations.EkycExceptionFilter]
[Authorize]
[Route("api/ekyc")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EkycController(IEkycService service) : ControllerBase
{
    private Guid? UserId() => (User.IsInRole("Customer") || User.IsInRole("Supporter")) && User.FindFirstValue(AuthConstants.LoginTypeClaim) == "USER"
        && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) && id != Guid.Empty ? id : null;
    [HttpGet("configuration")]
    public async Task<IActionResult> Configuration(CancellationToken ct) {
        if (UserId() == null) return Forbid();
        return Ok(ApiResponse<EkycConfiguration>.Ok(await service.ConfigurationAsync(ct)));
    }
    [HttpGet("sessions/latest")]
    public async Task<IActionResult> Latest(CancellationToken ct) {
        if (UserId() is not Guid user) return Forbid();
        return Ok(ApiResponse<EkycSessionResponse?>.Ok(await service.GetAsync(user, null, ct)));
    }
    [HttpGet("sessions/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) {
        if (UserId() is not Guid user) return Forbid();
        return Ok(ApiResponse<EkycSessionResponse?>.Ok(await service.GetAsync(user, id, ct)));
    }
    [HttpPost("sessions")]
    [EnableRateLimiting("ekyc")]
    public async Task<IActionResult> Create(CreateEkycSession request, CancellationToken ct) {
        if (UserId() is not Guid user) return Forbid();
        return Ok(ApiResponse<EkycSessionResponse>.Ok(await service.CreateAsync(user, request, ct)));
    }
    [HttpPost("sessions/{id:guid}/images")]
    [EnableRateLimiting("ekyc")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(16 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 16 * 1024 * 1024, MemoryBufferThreshold = 16 * 1024 * 1024)]
    public async Task<IActionResult> Submit(Guid id, [FromForm] EkycImagesForm form, CancellationToken ct) {
        if (UserId() is not Guid user) return Forbid();
        // Check ownership before reading the multipart image buffers.
        await service.GetAsync(user, id, ct);
        EkycImage? front = null, back = null, selfie = null; EkycImages? images = null; var queued = false;
        try {
            front = await Read(form.FrontImage, "front", ct); back = await Read(form.BackImage, "back", ct); selfie = await Read(form.SelfieImage, "selfie", ct);
            images = new(front, back, selfie); queued = await service.SubmitAsync(user, id, images, ct);
            return Accepted(new { success = true, data = new { verificationId = id, accepted = true }, message = "Verification accepted. Refresh this session for results." });
        } finally {
            if (!queued) {
                if (images != null) images.Dispose();
                else foreach (var image in new[] { front, back, selfie }) if (image != null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(image.Content);
            }
        }
    }
    private static async Task<EkycImage> Read(IFormFile? file, string slot, CancellationToken ct) {
        if (file == null || file.Length is < 12 or > 5 * 1024 * 1024) throw new ArgumentException("Provide three JPEG/PNG photos, each no larger than 5 MB.");
        await using var input = file.OpenReadStream(); using var memory = new MemoryStream(); var chunk = new byte[81920]; int count;
        while ((count = await input.ReadAsync(chunk, ct)) > 0) {
            if (memory.Length + count > 5 * 1024 * 1024) throw new ArgumentException("Photo exceeds the 5 MB limit.");
            await memory.WriteAsync(chunk.AsMemory(0, count), ct);
        }
        var bytes = memory.ToArray();
        var jpeg = bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
        var png = bytes.Length >= 8 && bytes.AsSpan(0,8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10});
        if (!jpeg && !png) { System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes); throw new ArgumentException("Photo content must be JPEG or PNG."); }
        return new(bytes, $"{slot}.{(jpeg ? "jpg" : "png")}", jpeg ? "image/jpeg" : "image/png");
    }
}
