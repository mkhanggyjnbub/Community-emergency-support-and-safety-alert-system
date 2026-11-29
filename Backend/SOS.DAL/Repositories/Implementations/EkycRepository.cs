using System.Buffers.Binary;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Ekyc;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;
namespace SOS.DAL.Repositories.Implementations;
public sealed class EkycRepository(SosDbContext db) : IEkycRepository
{
    public async Task<Notification?> RecordSubmissionNoticeAsync(Guid userId, Guid id, DateTime now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); await Lock(userId, ct);
        if (!await Owned(userId).AnyAsync(v => v.VerificationId == id, ct))
            throw new KeyNotFoundException("Verification not found.");
        if (await db.Notifications.AnyAsync(n => n.TargetId == id && n.NotificationType == NotificationConstants.IdentitySubmittedType, ct)) return null;
        var notice = IdentityNotice(userId, id, now, false);
        db.Notifications.Add(notice); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return notice;
    }

    private static Notification IdentityNotice(Guid userId, Guid id, DateTime now, bool approved) => new()
    {
        NotificationId = Guid.CreateVersion7(),
        NotificationType = approved ? NotificationConstants.IdentityApprovedType : NotificationConstants.IdentitySubmittedType,
        Title = approved ? "Identity verification successful" : "Identity verification request submitted",
        Content = approved ? "Congratulations! Your identity has been successfully verified." : "You have successfully submitted your identity verification request.",
        TargetType = "identity_verification", TargetId = id, CreatedAt = now, SentAt = now,
        NotificationRecipients = [new NotificationRecipient { RecipientId = Guid.CreateVersion7(), AppUserId = userId, DeliveryStatus = "pending" }]
    };
    public Task<bool> IsReadyAsync(CancellationToken ct) => Task.FromResult(true);
    public Task<bool> IsVerifiedAsync(Guid userId, CancellationToken ct) => db.EkycVerifications.AnyAsync(e => e.AppUserId == userId && e.Status == "approved", ct);
    private IQueryable<EkycVerification> Owned(Guid userId) => db.EkycVerifications.AsNoTracking().Where(e => e.AppUserId == userId);
    private IQueryable<EkycVerification> Latest(Guid userId) => Owned(userId).OrderByDescending(e => e.SubmittedAt).ThenByDescending(e => e.VerificationId);
    private Task Lock(Guid userId, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"ekyc:{userId:N}"},0))", ct);
    private static string Reference(string mode, Guid requestId) => $"sos-ekyc/v1/{mode}/{requestId:N}";
    public async Task<EkycVerification?> GetAsync(Guid userId, Guid? id, DateTime now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); await Lock(userId, ct);
        var row = id.HasValue ? await Owned(userId).SingleOrDefaultAsync(e => e.VerificationId == id, ct) : await Latest(userId).FirstOrDefaultAsync(ct);
        if (row != null) { EkycStoredSummary.Load(row); if (Expire(row, now)) { EkycStoredSummary.Save(row); db.EkycVerifications.Update(row); await db.SaveChangesAsync(ct); db.Entry(row).State = EntityState.Detached; } }
        await tx.CommitAsync(ct); return row;
    }
    private static bool Expire(EkycVerification row, DateTime now)
    {
        if (row.ProcessingState != "processing" || row.LeaseExpiresAt > now) return false;
        row.ProcessingState = "error"; row.Status = "pending"; row.DecisionState = "inconclusive";
        row.SafeErrorCode = "PROCESSING_EXPIRED"; row.CompletedAt = now; row.LeaseExpiresAt = null; return true;
    }
    public async Task<EkycVerification> CreateAsync(Guid userId, Guid requestId, string mode, string consentVersion, DateTime now, int limit, int cooldown, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); await Lock(userId, ct);
        if (!await db.AppUsers.AnyAsync(u => u.AppUserId == userId && u.Status == "active" && (u.UserType == "Customer" || u.UserType == "Supporter"), ct))
            throw new UnauthorizedAccessException("An active application user is required.");
        var reference = Reference(mode, requestId);
        var duplicate = await Owned(userId).FirstOrDefaultAsync(e => e.ProviderReference == reference, ct);
        if (duplicate != null) { EkycStoredSummary.Load(duplicate); await tx.CommitAsync(ct); return duplicate; }
        if (await IsVerifiedAsync(userId, ct)) throw new EkycStateException("Your identity is already verified.");
        var latest = await Latest(userId).FirstOrDefaultAsync(ct);
        if (latest != null) { EkycStoredSummary.Load(latest); if (Expire(latest, now)) EkycStoredSummary.Save(latest); }
        if (latest?.ProcessingState == "processing") throw new EkycStateException("Verification is already processing. Refresh its status instead of submitting again.");
        if (latest?.ConsentAt != null && latest.SubmittedAt.AddSeconds(cooldown) > now) throw new EkycStateException("Please wait for the verification cooldown before starting another attempt.");
        if (await Owned(userId).CountAsync(e => e.ProviderReference != null && e.ProviderReference.StartsWith("sos-ekyc/v1/") && e.SubmittedAt >= now.AddHours(-24), ct) >= limit)
            throw new EkycStateException("The daily verification limit has been reached. Please try again tomorrow.");
        now = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
        if (latest != null && now <= latest.SubmittedAt) now = latest.SubmittedAt.AddTicks(10);
        var row = new EkycVerification { VerificationId = Guid.CreateVersion7(), AppUserId = userId, ProviderMode = mode, ProviderReference = reference,
            ProcessingState = "draft", DecisionState = mode == "Mock" ? "demo_only" : "pending", CheckOutcome = mode == "Mock" ? "DemoOnly" : "Inconclusive",
            ClientRequestId = requestId, ConsentVersion = consentVersion, ConsentAt = now, SubmittedAt = now, Status = "pending" };
        EkycStoredSummary.Save(row); db.EkycVerifications.Add(row); await db.SaveChangesAsync(ct); db.Entry(row).State = EntityState.Detached; await tx.CommitAsync(ct); return row;
    }
    public async Task<bool> ClaimAsync(Guid userId, Guid id, DateTime now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct); await Lock(userId, ct);
        var latest = await Latest(userId).FirstOrDefaultAsync(ct);
        if (latest?.VerificationId != id) throw new EkycStateException("This verification was replaced by a newer session. Start again.");
        EkycStoredSummary.Load(latest);
        if (latest.ProcessingState != "draft") return false;
        if (latest.SubmittedAt.AddMinutes(10) < now) throw new EkycStateException("This capture session expired. Please start again.");
        latest.Status = "processing"; latest.ProcessingState = "processing"; latest.LeaseExpiresAt = now.AddMinutes(7);
        EkycStoredSummary.Save(latest); db.EkycVerifications.Update(latest); await db.SaveChangesAsync(ct); db.Entry(latest).State = EntityState.Detached; await tx.CommitAsync(ct); return true;
    }
    public async Task<bool> CompleteAsync(Guid userId, Guid id, EkycProviderResult result, DateTime now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await Lock(userId, ct);
        var latest = await Latest(userId).FirstOrDefaultAsync(ct);
        if (latest != null) EkycStoredSummary.Load(latest);
        if (!EkycSessionRules.CanComplete(latest, id, now) || latest == null) return false;
        var demo = latest.ProviderMode == "Mock" || result.IsMock;
        var safeSteps = EkycVerdicts.StepNames.Select(name => {
            var matches = result.Steps.Where(s => s.Name == name).ToArray();
            var step = matches.Length == 1 ? matches[0] : null;
            var status = demo ? "DemoOnly" : step?.Status is "Passed" or "Failed" or "Extracted" ? step.Status : "Inconclusive";
            return new EkycStepResult(name, status, SafeCode(step?.ErrorCode));
        }).ToArray();
        latest.StepResults = JsonSerializer.Serialize(safeSteps);
        latest.CheckOutcome = demo ? "DemoOnly" : safeSteps.Any(s => s.Status == "Failed") ? "Failed" : EkycVerdicts.AllPassed(safeSteps) && EkycVerdicts.AllPassed(result.Steps) ? "Passed" : "Inconclusive";
        latest.SafeErrorCode = SafeCode(result.ErrorCode); latest.ProcessingState = result.ErrorCode == null ? "completed" : "error";
        var verified = !demo && EkycSessionRules.CanVerify(latest);
        var duplicateDocument = false;
        if (verified)
        {
            if (result.DocumentFingerprint is not { Length: SHA256.HashSizeInBytes } fingerprint)
            {
                latest.SafeErrorCode = "DOCUMENT_NUMBER_UNAVAILABLE";
                latest.CheckOutcome = "Inconclusive";
                verified = false;
            }
            else
            {
                // The per-user lock allows different accounts to finish concurrently. Serialize claims for the same document as well.
                var documentLock = BinaryPrimitives.ReadInt64BigEndian(fingerprint);
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({documentLock})", ct);
                duplicateDocument = await db.EkycVerifications.AnyAsync(v => v.DocumentFingerprint == fingerprint, ct);
                verified = !duplicateDocument;
                if (verified)
                    latest.DocumentFingerprint = fingerprint;
                else
                    latest.SafeErrorCode = "DOCUMENT_ALREADY_VERIFIED";
            }
        }
        var rejected = duplicateDocument || (!demo && latest.CheckOutcome == "Failed" && result.ErrorCode == null);
        latest.Status = verified ? "approved" : rejected ? "rejected" : "pending";
        latest.DecisionState = demo ? "demo_only" : latest.Status == "pending" ? "inconclusive" : latest.Status;
        latest.RejectionReason = duplicateDocument ? "This document has already been used for identity verification."
            : rejected ? "Identity checks did not pass." : null;
        latest.CompletedAt = now; latest.LeaseExpiresAt = null;
        // No staff review and no image, OCR text or biometric templates are retained.
        latest.ReviewedAt = null; latest.ReviewedByStaffId = null;
        // CanComplete accepts this processing session only once; save approval and its notice together.
        if (verified) db.Notifications.Add(IdentityNotice(userId, id, now, true));
        EkycStoredSummary.Save(latest); db.EkycVerifications.Update(latest); await db.SaveChangesAsync(ct); db.Entry(latest).State = EntityState.Detached; await tx.CommitAsync(ct); return true;
    }
    internal static string? SafeCode(string? code) => code == null ? null : System.Text.RegularExpressions.Regex.IsMatch(code, "\\A[A-Z_]{3,48}\\z") ? code : "PROVIDER_RESPONSE_UNKNOWN";
}
