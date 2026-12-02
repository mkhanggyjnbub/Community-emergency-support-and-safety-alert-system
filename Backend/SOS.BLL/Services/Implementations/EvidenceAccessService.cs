using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.EvidenceAccess;
using SOS.BLL.Exceptions;
using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.BLL.Services.Implementations;

public sealed class EvidenceAccessService(
    IEvidenceAccessRepository access,
    IEvidenceRepository evidence,
    IUserRepository users,
    IStaffRepository staff,
    IAuthTokenRepository tokens,
    IAuthUnitOfWork unitOfWork,
    IVerificationTokenHasher tokenHasher,
    IEvidenceFileStorage files,
    INotificationRepository notifications,
    INotificationRealtimePublisher realtime,
    TimeProvider time,
    ILogger<EvidenceAccessService> logger,
    INotificationPushSender? push = null) : IEvidenceAccessService
{
    private static readonly TimeSpan RequestLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OtpCooldown = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan GrantLifetime = TimeSpan.FromMinutes(15);
    private const int MaximumOtpAttempts = 5;
    private static readonly Regex StoredFileName = new("^[a-f0-9]{32}\\.[a-z0-9]{2,8}$", RegexOptions.CultureInvariant);
    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<EvidenceAccessMetadataResponse> GetSendEvidenceAccessMetadataAsync(Guid adminId, Guid userId, Guid? sosId, CancellationToken ct = default)
    {
        await EnsureAdministratorAsync(adminId, ct);
        if (userId == Guid.Empty) throw new RequestValidationException("Target user is required.");
        if (!await users.ExistsAsync(x => x.AppUserId == userId && x.Status == "active", ct))
            throw new KeyNotFoundException("Active target user not found.");
        if (sosId is { } id && !await evidence.SosRequestOwnedByUserAsync(id, userId, ct))
            throw new KeyNotFoundException("SOS request was not found for this user.");
        var rows = await access.GetScopeEvidenceAsync(userId, sosId, [], sosId.HasValue, ct);
        if (!sosId.HasValue)
            rows = await access.GetScopeEvidenceAsync(userId, null,
                (await evidence.GetActiveAsync(userId, ct)).Select(x => x.EvidenceId).ToArray(), false, ct);
        return new EvidenceAccessMetadataResponse(userId, sosId,
            rows.Select(x => new EvidenceAccessMetadataItem(x.EvidenceId, x.SosRequestId, x.CreatedAt, x.Attachments.Count)).ToArray());
    }

    public async Task<EvidenceAccessRequestResponse> SendEvidenceAccessAsync(Guid adminId, SendEvidenceAccessRequest request, CancellationToken ct = default)
    {
        await EnsureAdministratorAsync(adminId, ct);
        ValidateSend(request);
        if (!await users.ExistsAsync(x => x.AppUserId == request.TargetUserId && x.Status == "active", ct))
            throw new KeyNotFoundException("Active target user not found.");
        var permissions = NormalizePermissions(request.Permissions);
        var scope = request.AllEvidenceForSos ? "sos" : "items";
        var selected = await access.GetScopeEvidenceAsync(request.TargetUserId, request.TargetSosRequestId,
            request.EvidenceIds.Distinct().ToArray(), request.AllEvidenceForSos, ct);
        if (request.AllEvidenceForSos && request.TargetSosRequestId is null)
            throw new RequestValidationException("An SOS request is required for all-evidence scope.");
        if (request.TargetSosRequestId is { } sosId && !await evidence.SosRequestOwnedByUserAsync(sosId, request.TargetUserId, ct))
            throw new KeyNotFoundException("SOS request was not found for this user.");
        if (selected.Count == 0 || (!request.AllEvidenceForSos && selected.Count != request.EvidenceIds.Distinct().Count()))
            throw new RequestValidationException("One or more Evidence records are invalid or outside the selected user scope.");
        if (request.TargetSosRequestId.HasValue && selected.Any(x => x.SosRequestId != request.TargetSosRequestId))
            throw new RequestValidationException("All selected Evidence must belong to the selected SOS request.");

        var selectedIds = selected.Select(x => x.EvidenceId).Order().ToArray();
        var result = await unitOfWork.ExecuteAsync($"evidence-access:create:{adminId:N}:{request.TargetUserId:N}", async token =>
        {
            var pending = await access.GetPendingCandidatesAsync(adminId, request.TargetUserId, request.TargetSosRequestId, token);
            var duplicate = pending.FirstOrDefault(x => x.RequestExpiresAt > Now
                && x.ScopeType == scope
                && x.RequestedPermissions.Order().SequenceEqual(permissions.Order(), StringComparer.Ordinal)
                && x.Items.Select(i => i.EvidenceId).Order().SequenceEqual(selectedIds));
            if (duplicate is not null) return (Request: duplicate, Notification: (Notification?)null);
            if (await access.CountRecentRequestsAsync(adminId, request.TargetUserId, Now.AddHours(-1), token) >= 3)
                throw new AuthRateLimitException(3600);

            var now = Now;
            var entity = new EvidenceAccessRequest
            {
                EvidenceAccessRequestId = Guid.CreateVersion7(), RequestedByStaffId = adminId,
                TargetUserId = request.TargetUserId, TargetSosRequestId = request.TargetSosRequestId,
                Reason = request.Reason.Trim(), ScopeType = scope, RequestedPermissions = permissions,
                Status = "pending", CreatedAt = now, RequestExpiresAt = now.Add(RequestLifetime),
                Items = selectedIds.Select(id => new EvidenceAccessRequestItem
                {
                    EvidenceAccessRequestItemId = Guid.CreateVersion7(), EvidenceId = id
                }).ToList()
            };
            await access.AddRequestAsync(entity, token);
            await AddAuditAsync(entity.EvidenceAccessRequestId, null, null, adminId, null, "request_created",
                new { scope, permissions, evidenceCount = selectedIds.Length }, token);
            var notice = await AddNotificationAsync(entity.TargetUserId, null, null, adminId,
                NotificationConstants.EvidenceAccessRequestedType, "Evidence access request",
                "An administrator is requesting access to your Evidence. Review the reason and scope before deciding.",
                entity.EvidenceAccessRequestId, token);
            return (Request: entity, Notification: notice);
        }, ct);
        if (result.Notification is not null) await PublishUserAsync(request.TargetUserId, result.Notification, ct);
        return await MapRequestAsync(result.Request, ct);
    }

    public async Task<IReadOnlyList<EvidenceAccessRequestResponse>> ViewEvidenceAccessesAsync(Guid adminId, CancellationToken ct = default)
    {
        await EnsureAdministratorAsync(adminId, ct);
        var rows = await access.GetRequestsForStaffAsync(adminId, ct);
        return await MapRequestsAsync(rows, ct);
    }

    public async Task<IReadOnlyList<EvidenceAccessRequestResponse>> GetEvidenceAccessReviewsAsync(Guid userId, CancellationToken ct = default) =>
        await MapRequestsAsync(await access.GetRequestsForUserAsync(userId, ct), ct);

    public async Task<EvidenceAccessRequestResponse> GetEvidenceAccessReviewAsync(Guid userId, Guid requestId, CancellationToken ct = default)
    {
        var request = await access.GetRequestAsync(requestId, ct) ?? throw new KeyNotFoundException("Evidence access request not found.");
        if (request.TargetUserId != userId) throw new ForbiddenException("This review belongs to another user.");
        return await MapRequestAsync(request, ct);
    }

    public async Task<EvidenceAccessOtpResponse> IssueEvidenceAccessReviewOtpAsync(Guid userId, Guid requestId, CancellationToken ct = default)
    {
        var delivery = await unitOfWork.ExecuteAsync(LockKey(requestId), async token =>
        {
            var request = await RequirePendingOwnedRequestAsync(userId, requestId, token);
            var latest = await tokens.FindLatestByContextAsync(userId, AuthConstants.EvidenceAccessApprovalPurpose, requestId, token);
            if (latest is not null && latest.CreatedAt.Add(OtpCooldown) > Now)
                throw new AuthRateLimitException(Math.Max(1, (int)Math.Ceiling((latest.CreatedAt.Add(OtpCooldown) - Now).TotalSeconds)));
            await tokens.InvalidateByContextAsync(userId, AuthConstants.EvidenceAccessApprovalPurpose, requestId, Now, token);
            var otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            var authToken = new AuthToken
            {
                TokenId = Guid.CreateVersion7(), AppUserId = userId, ContextId = requestId,
                Purpose = AuthConstants.EvidenceAccessApprovalPurpose, CreatedAt = Now, ExpiresAt = Now.Add(OtpLifetime)
            };
            authToken.TokenHash = tokenHasher.HashOtp(authToken.TokenId, authToken.Purpose, otp);
            await tokens.AddAsync(authToken, token);
            await AddAuditAsync(requestId, null, userId, null, null, "otp_issued_in_app", new { expiresAt = authToken.ExpiresAt }, token);
            return new EvidenceAccessOtpResponse(otp, authToken.ExpiresAt, (int)OtpCooldown.TotalSeconds);
        }, ct);
        return delivery;
    }

    public async Task<EvidenceAccessGrantResponse> ApproveEvidenceAccessReviewAsync(Guid userId, Guid requestId, ApproveEvidenceAccessRequest input, CancellationToken ct = default)
    {
        if (!Regex.IsMatch(input.Otp ?? string.Empty, "^[0-9]{6}$", RegexOptions.CultureInvariant))
            throw new RequestValidationException("OTP must contain exactly 6 digits.");
        var outcome = await unitOfWork.ExecuteAsync(LockKey(requestId), async token =>
        {
            var request = await RequirePendingOwnedRequestAsync(userId, requestId, token);
            var otp = await tokens.FindLatestByContextAsync(userId, AuthConstants.EvidenceAccessApprovalPurpose, requestId, token);
            if (otp is null || otp.UsedAt is not null || otp.ExpiresAt <= Now || otp.AttemptCount >= MaximumOtpAttempts)
                throw new RequestValidationException("Evidence access OTP is invalid or expired.");
            otp.AttemptCount++;
            if (!tokenHasher.VerifyOtp(otp.TokenId, otp.Purpose, input.Otp!, otp.TokenHash))
            {
                if (otp.AttemptCount >= MaximumOtpAttempts) otp.UsedAt = Now;
                await AddAuditAsync(requestId, null, userId, null, null, "otp_verification_failed",
                    new { attempts = otp.AttemptCount }, token);
                return (Grant: (EvidenceAccessGrant?)null, Notification: (Notification?)null);
            }
            var now = Now;
            otp.UsedAt = now;
            request.Status = "approved"; request.ApprovedAt = now;
            var grant = new EvidenceAccessGrant
            {
                EvidenceAccessGrantId = Guid.CreateVersion7(), EvidenceAccessRequestId = requestId,
                GrantedToStaffId = request.RequestedByStaffId, TargetUserId = userId,
                Permissions = request.RequestedPermissions, GrantedAt = now, ExpiresAt = now.Add(GrantLifetime),
                Status = "active", Request = request
            };
            await access.AddGrantAsync(grant, token);
            await AddAuditAsync(requestId, grant.EvidenceAccessGrantId, userId, null, null,
                "otp_verification_succeeded", new { }, token);
            await AddAuditAsync(requestId, grant.EvidenceAccessGrantId, userId, null, null, "request_approved",
                new { grant.ExpiresAt }, token);
            var notice = await AddNotificationAsync(null, request.RequestedByStaffId, userId, null,
                NotificationConstants.EvidenceAccessApprovedType, "Evidence access approved",
                "Your Evidence access request was approved for 15 minutes.", requestId, token);
            return (Grant: grant, Notification: notice);
        }, ct);
        if (outcome.Grant is null) throw new RequestValidationException("Invalid OTP or too many invalid attempts.");
        if (outcome.Notification is not null) await PublishStaffAsync(outcome.Grant.GrantedToStaffId, outcome.Notification, ct);
        return await MapGrantAsync(outcome.Grant, ct);
    }

    public async Task RejectEvidenceAccessReviewAsync(Guid userId, Guid requestId, CancellationToken ct = default)
    {
        var result = await unitOfWork.ExecuteAsync(LockKey(requestId), async token =>
        {
            var request = await RequirePendingOwnedRequestAsync(userId, requestId, token);
            request.Status = "rejected"; request.RejectedAt = Now;
            await tokens.InvalidateByContextAsync(userId, AuthConstants.EvidenceAccessApprovalPurpose, requestId, Now, token);
            await AddAuditAsync(requestId, null, userId, null, null, "request_rejected", new { }, token);
            return (request.RequestedByStaffId, Notice: await AddNotificationAsync(null, request.RequestedByStaffId,
                userId, null, NotificationConstants.EvidenceAccessRejectedType, "Evidence access rejected",
                "The user rejected your Evidence access request.", requestId, token));
        }, ct);
        await PublishStaffAsync(result.RequestedByStaffId, result.Notice, ct);
    }

    public async Task<IReadOnlyList<EvidenceAccessGrantResponse>> GetReviewedEvidenceAccessGrantsAsync(Guid userId, CancellationToken ct = default)
    {
        var grants = await access.GetGrantsForUserAsync(userId, ct);
        var result = new List<EvidenceAccessGrantResponse>(grants.Count);
        foreach (var grant in grants) result.Add(await MapGrantAsync(grant, ct));
        return result;
    }

    public async Task RevokeEvidenceAccessReviewAsync(Guid userId, Guid grantId, CancellationToken ct = default)
    {
        var result = await unitOfWork.ExecuteAsync($"evidence-access:grant:{grantId:N}", async token =>
        {
            var grant = await access.GetGrantAsync(grantId, token) ?? throw new KeyNotFoundException("Evidence access grant not found.");
            if (grant.TargetUserId != userId) throw new ForbiddenException("This grant belongs to another user.");
            if (grant.RevokedAt is not null) return (grant.GrantedToStaffId, Notice: (Notification?)null);
            if (grant.ExpiresAt <= Now) throw new ConflictException("Evidence access permission has expired.");
            grant.RevokedAt = Now; grant.Status = "revoked";
            await AddAuditAsync(grant.EvidenceAccessRequestId, grantId, userId, null, null, "grant_revoked", new { }, token);
            var notice = await AddNotificationAsync(null, grant.GrantedToStaffId, userId, null,
                NotificationConstants.EvidenceAccessRevokedType, "Evidence access revoked",
                "The user revoked your Evidence access permission.", grant.EvidenceAccessRequestId, token);
            return (grant.GrantedToStaffId, Notice: notice);
        }, ct);
        if (result.Notice is not null) await PublishStaffAsync(result.GrantedToStaffId, result.Notice, ct);
    }

    public async Task<GrantedEvidenceResponse> ViewEvidenceAccessAsync(Guid adminId, Guid grantId, Guid evidenceId, CancellationToken ct = default)
    {
        var row = await ValidatePermissionAsync(adminId, grantId, evidenceId, "view", ct);
        await AddAccessAuditAndSaveAsync(row.Grant, adminId, evidenceId, "evidence_viewed", new { }, ct);
        return new GrantedEvidenceResponse(row.Evidence.EvidenceId, row.Evidence.SosRequestId,
            row.Evidence.EvidenceTitle, row.Evidence.Description, row.Evidence.CreatedAt,
            row.Evidence.Attachments.OrderBy(x => x.SortOrder).Select(x => new GrantedEvidenceAttachmentResponse(
                x.EvidenceAttachmentId, x.MediaType, x.FileSizeBytes, x.CapturedAt, x.SortOrder)).ToArray());
    }

    public async Task<GrantedEvidenceExportManifestResponse> GetEvidenceAccessExportManifestAsync(Guid adminId, Guid grantId,
        Guid evidenceId, CancellationToken ct = default)
    {
        var row = await ValidatePermissionAsync(adminId, grantId, evidenceId, "export", ct);
        await AddAccessAuditAndSaveAsync(row.Grant, adminId, evidenceId, "evidence_export_manifest_viewed", new { }, ct);
        return new GrantedEvidenceExportManifestResponse(evidenceId,
            row.Evidence.Attachments.OrderBy(x => x.SortOrder).Select(x => new GrantedEvidenceAttachmentResponse(
                x.EvidenceAttachmentId, x.MediaType, x.FileSizeBytes, x.CapturedAt, x.SortOrder)).ToArray());
    }

    public async Task<EvidenceAccessFile> ExportEvidenceAccessAsync(Guid adminId, Guid grantId,
        CancellationToken ct = default)
    {
        var grant = await ValidateGrantPermissionAsync(adminId, grantId, "export", ct);
        var archiveStream = new MemoryStream();
        var manifestEvidence = new List<object>();
        var attachmentCount = 0;

        using (var archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var evidenceIndex = 0;
            foreach (var item in grant.Request.Items.OrderBy(x => x.EvidenceId))
            {
                ct.ThrowIfCancellationRequested();
                var row = await access.GetEvidenceAsync(grant.TargetUserId, item.EvidenceId, ct)
                    ?? throw new KeyNotFoundException("Evidence not found.");
                evidenceIndex++;
                var folder = $"evidence-{evidenceIndex:D2}_{SafeArchiveSegment(row.EvidenceTitle)}";
                var manifestAttachments = new List<object>();
                var attachmentIndex = 0;

                var infoEntry = archive.CreateEntry($"{folder}/evidence-info.txt", CompressionLevel.Fastest);
                await using (var infoStream = infoEntry.Open())
                await using (var writer = new StreamWriter(infoStream, new UTF8Encoding(false)))
                {
                    var info = string.Join(Environment.NewLine,
                        $"Title: {row.EvidenceTitle}",
                        $"Description: {row.Description ?? "No description"}",
                        $"Evidence ID: {row.EvidenceId}",
                        $"SOS Request ID: {row.SosRequestId?.ToString() ?? "None"}",
                        $"Created at (UTC): {row.CreatedAt:O}");
                    await writer.WriteAsync(info.AsMemory(), ct);
                }

                foreach (var attachment in row.Attachments.OrderBy(x => x.SortOrder))
                {
                    var storedFileName = GetStoredFileName(attachment.FileUrl)
                        ?? throw new ConflictException("Evidence attachment storage reference is invalid.");
                    var content = await files.DownloadAsync(grant.TargetUserId, storedFileName, ct)
                        ?? throw new KeyNotFoundException("Evidence attachment file not found.");
                    attachmentIndex++;
                    attachmentCount++;
                    var extension = Path.GetExtension(storedFileName).ToLowerInvariant();
                    var entryPath = $"{folder}/attachment-{attachmentIndex:D2}_{attachment.EvidenceAttachmentId:N}{extension}";
                    var entry = archive.CreateEntry(entryPath, CompressionLevel.Fastest);
                    await using (var entryStream = entry.Open())
                    {
                        await entryStream.WriteAsync(content.Bytes, ct);
                    }

                    manifestAttachments.Add(new
                    {
                        attachmentId = attachment.EvidenceAttachmentId,
                        attachment.MediaType,
                        attachment.FileSizeBytes,
                        attachment.CapturedAt,
                        attachment.SortOrder,
                        file = entryPath,
                        sha256 = Convert.ToHexStringLower(SHA256.HashData(content.Bytes))
                    });
                }

                manifestEvidence.Add(new
                {
                    evidenceId = row.EvidenceId,
                    row.SosRequestId,
                    title = row.EvidenceTitle,
                    row.Description,
                    row.CreatedAt,
                    attachments = manifestAttachments
                });
            }

            var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Fastest);
            await using var manifestStream = manifestEntry.Open();
            await JsonSerializer.SerializeAsync(manifestStream, new
            {
                grantId = grant.EvidenceAccessGrantId,
                requestId = grant.EvidenceAccessRequestId,
                grant.TargetUserId,
                grant.GrantedAt,
                grant.ExpiresAt,
                exportedAt = Now,
                evidence = manifestEvidence
            }, cancellationToken: ct);
        }

        var bytes = archiveStream.ToArray();
        await AddAuditAsync(grant.EvidenceAccessRequestId, grant.EvidenceAccessGrantId, null, adminId, null,
            "evidence_archive_exported", new
            {
                evidenceCount = manifestEvidence.Count,
                attachmentCount,
                sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes))
            }, ct);
        await access.SaveChangesAsync(ct);
        return new EvidenceAccessFile(bytes, "application/zip", $"evidence-access-{grantId:N}.zip");
    }

    public async Task<EvidenceAccessFile> DownloadEvidenceAccessAttachmentAsync(Guid adminId, Guid grantId, Guid evidenceId,
        Guid attachmentId, bool export, CancellationToken ct = default)
    {
        var row = await ValidatePermissionAsync(adminId, grantId, evidenceId, export ? "export" : "view", ct);
        var attachment = row.Evidence.Attachments.SingleOrDefault(x => x.EvidenceAttachmentId == attachmentId)
            ?? throw new KeyNotFoundException("Evidence attachment not found.");
        var fileName = GetStoredFileName(attachment.FileUrl)
            ?? throw new ConflictException("Evidence attachment storage reference is invalid.");
        var content = await files.DownloadAsync(row.Grant.TargetUserId, fileName, ct)
            ?? throw new KeyNotFoundException("Evidence attachment file not found.");
        var sha256 = export ? Convert.ToHexStringLower(SHA256.HashData(content.Bytes)) : null;
        await AddAccessAuditAndSaveAsync(row.Grant, adminId, evidenceId,
            export ? "evidence_exported" : "evidence_attachment_viewed",
            new { attachmentId, fileName, sha256 }, ct);
        return new EvidenceAccessFile(content.Bytes, content.ContentType, fileName);
    }

    private async Task<(EvidenceAccessGrant Grant, Evidence Evidence)> ValidatePermissionAsync(Guid adminId, Guid grantId,
        Guid evidenceId, string permission, CancellationToken ct)
    {
        var grant = await ValidateGrantPermissionAsync(adminId, grantId, permission, ct);
        if (!grant.Request.Items.Any(x => x.EvidenceId == evidenceId))
            throw new ForbiddenException("Evidence is outside the approved scope.");
        var row = await access.GetEvidenceAsync(grant.TargetUserId, evidenceId, ct)
            ?? throw new KeyNotFoundException("Evidence not found.");
        return (grant, row);
    }

    private async Task<EvidenceAccessGrant> ValidateGrantPermissionAsync(Guid adminId, Guid grantId,
        string permission, CancellationToken ct)
    {
        await EnsureAdministratorAsync(adminId, ct);
        var grant = await access.GetGrantAsync(grantId, ct)
            ?? throw new KeyNotFoundException("Evidence access grant not found.");
        if (grant.GrantedToStaffId != adminId)
            throw new ForbiddenException("This permission belongs to another administrator.");
        if (grant.Request.Status != "approved" || grant.RevokedAt is not null || grant.Status == "revoked")
            throw new ForbiddenException("Evidence access permission has expired or was revoked.");
        if (grant.ExpiresAt <= Now || grant.Status == "expired")
        {
            if (grant.Status != "expired")
            {
                grant.Status = "expired";
                await AddAuditAsync(grant.EvidenceAccessRequestId, grant.EvidenceAccessGrantId, null, adminId,
                    null, "grant_expired", new { grant.ExpiresAt }, ct);
                await access.SaveChangesAsync(ct);
            }
            throw new ForbiddenException("Evidence access permission has expired or was revoked.");
        }
        if (grant.Status != "active") throw new ForbiddenException("Evidence access permission is not active.");
        if (!grant.Permissions.Contains(permission, StringComparer.Ordinal))
            throw new ForbiddenException($"The grant does not include {permission} permission.");
        return grant;
    }

    private async Task<EvidenceAccessRequest> RequirePendingOwnedRequestAsync(Guid userId, Guid requestId, CancellationToken ct)
    {
        var request = await access.GetRequestAsync(requestId, ct) ?? throw new KeyNotFoundException("Evidence access request not found.");
        if (request.TargetUserId != userId) throw new ForbiddenException("This request belongs to another user.");
        if (request.Status != "pending") throw new ConflictException("Evidence access request is no longer pending.");
        if (request.RequestExpiresAt <= Now)
        {
            request.Status = "expired";
            await AddAuditAsync(requestId, null, userId, null, null, "request_expired", new { }, ct);
            throw new ConflictException("Evidence access request has expired.");
        }
        return request;
    }

    private async Task EnsureAdministratorAsync(Guid staffId, CancellationToken ct)
    {
        var entity = await staff.FirstOrDefaultAsync(x => x.StaffId == staffId, ct);
        if (entity is null || !string.Equals(entity.Position, "Administrator", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(entity.Status, "active", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("RequestEvidenceAccess permission is required.");
    }

    private static void ValidateSend(SendEvidenceAccessRequest request)
    {
        if (request.TargetUserId == Guid.Empty) throw new RequestValidationException("Target user is required.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 1000)
            throw new RequestValidationException("Reason is required and must not exceed 1000 characters.");
        if (!request.AllEvidenceForSos && (request.EvidenceIds is null || request.EvidenceIds.Count == 0))
            throw new RequestValidationException("Select at least one Evidence record.");
    }

    private static string[] NormalizePermissions(IReadOnlyList<string> values)
    {
        var result = (values ?? []).Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).Distinct().Order().ToArray();
        if (result.Length == 0 || result.Any(x => x is not ("view" or "export")))
            throw new RequestValidationException("Permissions must contain View, Export, or both.");
        return result;
    }

    private async Task<IReadOnlyList<EvidenceAccessRequestResponse>> MapRequestsAsync(IReadOnlyList<EvidenceAccessRequest> rows, CancellationToken ct)
    {
        var result = new List<EvidenceAccessRequestResponse>(rows.Count);
        foreach (var row in rows) result.Add(await MapRequestAsync(row, ct));
        return result;
    }

    private async Task<EvidenceAccessRequestResponse> MapRequestAsync(EvidenceAccessRequest row, CancellationToken ct)
    {
        var admin = await staff.FirstOrDefaultAsync(x => x.StaffId == row.RequestedByStaffId, ct);
        return new EvidenceAccessRequestResponse(row.EvidenceAccessRequestId, row.RequestedByStaffId,
            admin?.FullName ?? "Administrator", row.TargetUserId, row.TargetSosRequestId, row.Reason, row.ScopeType,
            row.Items.Select(x => x.EvidenceId).ToArray(), row.RequestedPermissions, RequestStatus(row), row.CreatedAt,
            row.RequestExpiresAt, row.ApprovedAt, row.RejectedAt,
            row.Grant is null ? null : await MapGrantAsync(row.Grant, ct));
    }

    private async Task<EvidenceAccessGrantResponse> MapGrantAsync(EvidenceAccessGrant row, CancellationToken ct)
    {
        var admin = await staff.FirstOrDefaultAsync(x => x.StaffId == row.GrantedToStaffId, ct);
        return new EvidenceAccessGrantResponse(row.EvidenceAccessGrantId, row.EvidenceAccessRequestId,
            row.GrantedToStaffId, admin?.FullName ?? "Administrator", row.TargetUserId,
            row.Request.Items.Select(x => x.EvidenceId).ToArray(), row.Permissions, row.GrantedAt, row.ExpiresAt,
            row.RevokedAt, GrantStatus(row));
    }

    private string RequestStatus(EvidenceAccessRequest row) => row.Status == "pending" && row.RequestExpiresAt <= Now ? "expired" : row.Status;
    private string GrantStatus(EvidenceAccessGrant row) => row.RevokedAt is not null ? "revoked" : row.ExpiresAt <= Now ? "expired" : row.Status;

    private Task AddAuditAsync(Guid requestId, Guid? grantId, Guid? userId, Guid? staffId, Guid? evidenceId,
        string action, object metadata, CancellationToken ct) => access.AddAuditAsync(new EvidenceAccessAuditLog
        {
            EvidenceAccessAuditLogId = Guid.CreateVersion7(), EvidenceAccessRequestId = requestId,
            EvidenceAccessGrantId = grantId, ActorAppUserId = userId, ActorStaffId = staffId,
            EvidenceId = evidenceId, Action = action, CreatedAt = Now, Metadata = JsonSerializer.Serialize(metadata)
        }, ct);

    private async Task AddAccessAuditAndSaveAsync(EvidenceAccessGrant grant, Guid adminId, Guid evidenceId,
        string action, object metadata, CancellationToken ct)
    {
        await AddAuditAsync(grant.EvidenceAccessRequestId, grant.EvidenceAccessGrantId, null, adminId, evidenceId, action, metadata, ct);
        await access.SaveChangesAsync(ct);
    }

    private async Task<Notification> AddNotificationAsync(Guid? userId, Guid? staffId, Guid? createdByUserId,
        Guid? createdByStaffId, string type, string title, string content, Guid requestId, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var notice = new Notification
        {
            NotificationId = id, CreatedByAppUserId = createdByUserId, CreatedByStaffId = createdByStaffId,
            NotificationType = type, Title = title, Content = content,
            TargetType = NotificationConstants.EvidenceAccessRequestTarget, TargetId = requestId,
            CreatedAt = Now, LifecycleStatus = NotificationConstants.SentStatus, SentAt = Now,
            NotificationRecipients = [new NotificationRecipient
            {
                RecipientId = Guid.CreateVersion7(), NotificationId = id, AppUserId = userId, StaffId = staffId,
                DeliveryStatus = NotificationConstants.PendingDeliveryStatus
            }]
        };
        await notifications.AddAsync(notice, ct);
        return notice;
    }

    private async Task PublishUserAsync(Guid userId, Notification notice, CancellationToken ct)
    {
        try { await realtime.PublishToUserAsync(userId, notice.ToQueuedResponse(), ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning(ex, "Evidence access notification realtime delivery failed."); }
        if (push is null || notice.NotificationType != NotificationConstants.EvidenceAccessRequestedType) return;
        try
        {
            var deviceTokens = await notifications.GetActivePushTokensAsync([userId], ct);
            await push.SendEmergencyAsync(deviceTokens, notice.NotificationId, notice.Title, notice.Content,
                "Community SOS", "Administrator", notice.CreatedAt, notice.NotificationType, ct,
                notice.TargetType, notice.TargetId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Evidence access push delivery failed; the request remains in the inbox.");
        }
    }

    private async Task PublishStaffAsync(Guid staffId, Notification notice, CancellationToken ct)
    {
        try { await realtime.PublishToStaffAsync(staffId, notice.ToQueuedResponse(), ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning(ex, "Evidence access notification realtime delivery failed."); }
    }

    private static string? GetStoredFileName(string fileUrl)
    {
        if (!Uri.TryCreate(fileUrl, UriKind.RelativeOrAbsolute, out var uri)) return null;
        var path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString.Split('?')[0];
        var name = path.Split('/').LastOrDefault();
        return path.Contains("/api/evidence/file/", StringComparison.OrdinalIgnoreCase)
            && name is not null && StoredFileName.IsMatch(name) ? name : null;
    }

    private static string SafeArchiveSegment(string value)
    {
        var cleaned = Regex.Replace(value.Trim(), @"[^\p{L}\p{N}\-_ ]+", "_");
        cleaned = Regex.Replace(cleaned, @"\s+", "-").Trim('-', '_');
        if (cleaned.Length > 80) cleaned = cleaned[..80].TrimEnd('-', '_');
        return cleaned.Length == 0 ? "Evidence" : cleaned;
    }

    private static string LockKey(Guid requestId) => $"evidence-access:request:{requestId:N}";
}
