using System.Text.Json;
using Microsoft.Extensions.Options;
using SOS.BLL.DTOs.Ekyc;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.BackgroundJobs;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.BLL.Mappings;
using SOS.Shared.Constants;
using Microsoft.Extensions.Logging;
namespace SOS.BLL.Services.Implementations;
public sealed class EkycService(IEkycRepository repository, IEkycProvider provider, EkycJobQueue queue,
    IOptions<EkycOptions> options, TimeProvider clock, INotificationRepository? notifications = null,
    INotificationRealtimePublisher? realtime = null, ILogger<EkycService>? logger = null) : IEkycService
{
    public const string ConsentVersion = "2026-11-30-v2";
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private async Task Ready(CancellationToken ct) {
        if (!await repository.IsReadyAsync(ct)) throw new EkycStateException("Identity verification is not configured yet. Please contact support.");
    }
    public async Task<EkycConfiguration> ConfigurationAsync(CancellationToken ct) => new(provider.Mode, provider.Mode == "Mock",
        await repository.IsReadyAsync(ct), provider.Mode == "VNPT", ConsentVersion, 5 * 1024 * 1024, Math.Clamp(options.Value.AttemptsPerDay, 1, 10), Math.Max(60,options.Value.CooldownSeconds),
        "Your ID front, ID back and selfie are processed for identity checks. VNPT mode sends images to VNPT through our backend; Mock is a simulation. For successful VNPT checks, we store a keyed code derived from your personal identification number to prevent the same document from verifying multiple accounts. We do not retain the original images, identification number or raw OCR. Provider-side retention depends on your tenant agreement. Photo checks are not challenge-based liveness or chip/C06 verification. VNPT results are evaluated automatically. Unrecognized or incomplete results do not verify your account.");
    public async Task<EkycSessionResponse?> GetAsync(Guid userId, Guid? id, CancellationToken ct) {
        await Ready(ct); var row = await repository.GetAsync(userId, id, Now, ct);
        if (row == null && id != null) throw new KeyNotFoundException("Verification not found.");
        return row == null ? null : Map(row, await repository.IsVerifiedAsync(userId, ct));
    }
    public async Task<EkycSessionResponse> CreateAsync(Guid userId, CreateEkycSession request, CancellationToken ct) {
        await Ready(ct);
        if (userId == Guid.Empty || request.ClientRequestId == Guid.Empty || !request.Consent || request.ConsentVersion != ConsentVersion)
            throw new ArgumentException("Read the current identity verification notice and provide your consent before continuing.");
        if (request.ExpectedProvider != provider.Mode) throw new ArgumentException("The verification provider changed. Reload the notice and provide consent again.");
        var row = await repository.CreateAsync(userId, request.ClientRequestId, provider.Mode, ConsentVersion, Now,
            Math.Clamp(options.Value.AttemptsPerDay, 1, 10), Math.Max(60, options.Value.CooldownSeconds), ct);
        return Map(row, await repository.IsVerifiedAsync(userId, ct));
    }
    public async Task<bool> SubmitAsync(Guid userId, Guid id, EkycImages images, CancellationToken ct) {
        await Ready(ct);
        var owned = await repository.GetAsync(userId, id, Now, ct) ?? throw new KeyNotFoundException("Verification not found.");
        if (owned.ProviderMode != provider.Mode) throw new EkycStateException("The verification provider changed. Start a new session.");
        if (owned.ProviderMode == "VNPT" && owned.ProcessingState == "draft" && owned.ConsentVersion != ConsentVersion)
            throw new EkycStateException("The verification notice has changed. Start a new attempt and provide consent again.");
        if (!await repository.ClaimAsync(userId, id, Now, ct)) return false;
        if (queue.TryEnqueue(new EkycJob(userId, id, images))) {
            try { await PublishNoticeAsync(userId, await repository.RecordSubmissionNoticeAsync(userId, id, Now, ct), ct); }
            catch (Exception) { logger?.LogWarning("Identity request was submitted but its notification could not be delivered."); }
            return true;
        }
        await repository.CompleteAsync(userId, id, Error("QUEUE_BUSY"), Now, ct);
        throw new EkycStateException("Verification is busy. Wait one minute and try a new session.");
    }
    public async Task ProcessAsync(Guid userId, Guid id, EkycImages images, CancellationToken ct) {
        var row = await repository.GetAsync(userId, id, Now, ct);
        if (row?.ProcessingState != "processing" || row.ProviderMode != provider.Mode) return;
        EkycProviderResult result;
        try { result = await provider.VerifyAsync(id, images, ct); }
        catch (OperationCanceledException) { result = Error("PROCESSING_EXPIRED"); }
        catch (Exception) { result = Error("PROVIDER_RESPONSE_UNKNOWN"); } // Never log provider bodies or image data.
        using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        if (await repository.CompleteAsync(userId, id, result, Now, finish.Token) && notifications is not null) {
            try {
                var notice = await notifications.FirstOrDefaultAsync(n => n.TargetId == id && n.NotificationType == NotificationConstants.IdentityApprovedType, finish.Token);
                await PublishNoticeAsync(userId, notice, finish.Token);
            } catch (Exception) { logger?.LogWarning("Identity verification finished but its realtime notification could not be delivered."); }
        }
    }
    private Task PublishNoticeAsync(Guid userId, Notification? notice, CancellationToken ct) => notice is null || realtime is null
        ? Task.CompletedTask : realtime.PublishToUserAsync(userId, notice.ToQueuedResponse(), ct);
    private static EkycProviderResult Error(string code) => new(false, EkycVerdicts.StepNames.Select(n => new EkycStepResult(n, "Inconclusive", code)).ToArray(), code);
    private EkycSessionResponse Map(EkycVerification row, bool verified) {
        var steps = JsonSerializer.Deserialize<EkycStepResult[]>(row.StepResults) ?? [];
        var guidance = row.ProviderMode == "Legacy" && row.Status == "approved" ? "Your account has an existing approved identity record. This is not a new VNPT verification."
            : row.ProviderMode == "Mock" ? "Demo only. Images have not been analyzed and your account is not verified by this session."
            : row.DecisionState == "approved" ? "Identity verification completed successfully through VNPT."
            : row.SafeErrorCode != null ? Guidance(row.SafeErrorCode)
            : row.DecisionState == "rejected" ? "Identity checks did not pass. Retake clear photos and start a new session within the retry limit."
            : row.ProcessingState == "processing" ? "Processing your images. Keep this screen open or refresh the session later."
            : row.CheckOutcome == "Passed" ? "The checks completed, but identity verification has not been confirmed. Contact support before retrying."
            : row.ProcessingState == "draft" ? "Capture the three photos and submit this session."
            : "Some checks failed or could not be interpreted. This is not an identity approval. Review the results and retake clear photos if needed.";
        return new(row.VerificationId, row.ProviderMode, row.ProcessingState, row.CheckOutcome, row.DecisionState, verified && row.Status == "approved" && row.ProviderMode != "Mock",
            steps.Select(s => new EkycStepResponse(s.Name, s.Status, s.ErrorCode)).ToArray(), row.SubmittedAt, row.CompletedAt,
            row.SafeErrorCode, guidance);
    }
    private static string Guidance(string code) => code switch {
        "DOCUMENT_ALREADY_VERIFIED" => "This document has already been used for identity verification. Contact support if you believe this is an error.",
        "DOCUMENT_NUMBER_UNAVAILABLE" => "VNPT did not return a usable identification number. Retake clear photos of the ID card and start a new session.",
        "DOCUMENT_FINGERPRINT_NOT_CONFIGURED" => "Identity verification setup is incomplete. Contact support before resubmitting.",
        "PROVIDER_AUTH_REQUIRED" or "PROVIDER_NOT_CONFIGURED" or "PROVIDER_CONFIGURATION" => "VNPT credentials need administrator attention. Do not keep resubmitting; contact support.",
        "PROVIDER_BUSINESS_ERROR" or "PROVIDER_REJECTED_REQUEST" => "VNPT could not process the request. Contact support with the support reference; do not assume the ID document was rejected.",
        "PROVIDER_UPLOAD_UNKNOWN" => "VNPT did not return a recognized upload reference. Contact support before retrying.",
        "PROVIDER_PERMISSION" => "The provider has not granted the required API permission. Contact the administrator.",
        "PROVIDER_QUOTA" => "The provider quota has been reached. Please wait and contact support before retrying.",
        "PROCESSING_EXPIRED" or "PROVIDER_TIMEOUT" or "PROVIDER_UNAVAILABLE" => "Processing could not finish. Check your connection and try a new session after the cooldown.",
        _ => "The provider result could not be confirmed. Retake clear photos or contact support. Your account has not been approved by this session."
    };
}
