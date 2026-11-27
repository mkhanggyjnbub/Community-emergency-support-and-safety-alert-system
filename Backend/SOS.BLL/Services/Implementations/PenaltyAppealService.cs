using SOS.BLL.DTOs.Realtime;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;
using Microsoft.Extensions.Logging;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.BLL.DTOs.Violations;
using SOS.BLL.Exceptions;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class PenaltyAppealService(IPenaltyAppealRepository repository, TimeProvider clock,
    IEmailSender? emails = null, ILogger<PenaltyAppealService>? logger = null,
    ICredibilitySupportRealtimePublisher? realtime = null)
{
    public async Task<PenaltyAppealPage> ListAsync(Guid? userId, string? role, string? status,
        string? scope, string? severity, string? search, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Clamp(page, 1, 1_000_000);
        pageSize = Math.Clamp(pageSize, 1, 100);
        if (status is not (null or "pending" or "accepted" or "rejected"))
            throw new RequestValidationException("Invalid appeal status.");
        if (scope is not (null or "account" or "supporter" or "points"))
            throw new RequestValidationException("Invalid penalty scope.");
        var (items, total) = await repository.ListAsync(userId, role, status, scope, severity, search?.Trim(), page, pageSize, ct);
        return new(items.Select(item => Map(item, userId.HasValue)).ToArray(), total, page, pageSize);
    }

    public async Task<PenaltyAppealDto> GetAsync(Guid id, Guid? userId, string? role, CancellationToken ct) =>
        Map(await repository.GetAsync(id, userId, role, ct) ?? throw new KeyNotFoundException("Penalty appeal not found."),
            userId.HasValue);

    public async Task<PenaltyAppealDto> SubmitAsync(Guid id, Guid userId, SubmitPenaltyAppealRequest request, CancellationToken ct)
    {
        var (submitted, reviewerRole) = await repository.SubmitAsync(id, userId, ValidateText(request.Reason, "Reason", 2000), ct);
        await PublishAsync(submitted, "created", reviewerRole, ct);
        return Map(submitted, true);
    }

    public async Task<PenaltyAppealDto> ReviewAsync(Guid id, Guid staffId, string role,
        ReviewPenaltyAppealRequest request, CancellationToken ct)
    {
        if (request.Decision is not ("accepted" or "rejected"))
            throw new RequestValidationException("Decision must be accepted or rejected.");
        var reviewed = await repository.ReviewAsync(id, staffId, role, request.Decision,
            ValidateText(request.ReviewNote, "Review note", 1000), ct);
        await PublishAsync(reviewed, "reviewed", role, ct);
        if (request.Decision == "rejected" && reviewed.AccountSuspensionFrom is { } start && emails is not null)
        {
            var until = reviewed.AppliedPermanentSuspension ? (DateTime?)null : start.AddMinutes(reviewed.AppliedSuspensionMinutes);
            var email = new SOS.DAL.Repositories.Models.ReportBanEmailData(reviewed.User.Email,
                reviewed.Behavior.BehaviorName, reviewed.AppealReviewNote!, reviewed.SourceReportId ?? id, start,
                until, reviewed.AppliedPermanentSuspension);
            try { await emails.SendEmailAsync(reviewed.User.Email, "Penalty appeal rejected", AccountSuspensionEmail.Format(email), ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger?.LogWarning(ex, "Could not send the suspension notice after appeal {ViolationRecordId} was reviewed.", id);
            }
        }
        return Map(reviewed, false);
    }

    private Task PublishAsync(ViolationRecord item, string operation, string role, CancellationToken ct) =>
        realtime is null ? Task.CompletedTask : RealtimePublishHelper.TryPublishAsync(
            () => realtime.PublishRestoreRequestChangedAsync(new RestoreRequestChangedDto(
                Guid.NewGuid(), item.UserId, item.Appeal!.RestoreRequestId, "penalty_appeal",
                operation, item.Appeal.Status, clock.GetUtcNow().UtcDateTime, role), ct),
            logger, CredibilityRealtimeConstants.RestoreRequestChangedEvent, item.ViolationRecordId, ct);

    private static string ValidateText(string? value, string label, int maximum)
    {
        var text = value?.Trim() ?? "";
        if (text.Length is < 5 || text.Length > maximum)
            throw new RequestValidationException($"{label} must be between 5 and {maximum} characters.");
        return text;
    }

    private PenaltyAppealDto Map(ViolationRecord item, bool owner)
    {
        var deadline = item.AppealDeadline!.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var start = item.AccountSuspensionFrom;
        var hasAccountSuspension = item.AppliedPermanentSuspension || item.AppliedSuspensionMinutes > 0;
        var status = item.AppealDecision ?? (item.AppealSubmittedAt.HasValue ? "pending" : now >= deadline ? "expired" : "available");
        return new(item.ViolationRecordId, owner ? null : item.SourceReportId, item.User.FullName, item.Behavior.BehaviorName,
            item.Behavior.Description, item.Behavior.Severity, item.AppliedCredibilityDeduction,
            item.AppliedSupportPointDeduction, item.AppliedSuspensionMinutes, hasAccountSuspension ? "account" : item.SupporterSuspensionUntil.HasValue ? "supporter" : "points",
            item.CreatedAt, deadline, owner && status == "available", status, start,
            item.AppliedPermanentSuspension ? null : start?.AddMinutes(item.AppliedSuspensionMinutes),
            item.AppliedPermanentSuspension, item.SupporterSuspensionUntil, item.AppealSubmittedAt.HasValue ? item.AppealReason : null, item.AppealSubmittedAt, item.AppealReviewNote,
            item.AppealReviewedAt, item.Appeal?.RestoreRequestId);
    }
}
