using SOS.BLL.Mappings;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.DTOs.Comments;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.Exceptions;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;
using System.Text.Json;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using Microsoft.Extensions.Logging;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Services.Implementations;

public sealed class ReportService : IReportService
{
    private readonly IEmailSender? _emails;
    private readonly INotificationRealtimePublisher? _notificationRealtime;
    private readonly IReportAccessContext? _access;
    private readonly IReportRepository _reportRepository;
    private readonly ICommentRepository _commentRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IUserRepository _users;
    private readonly ISosRequestRepository? _sos;
    private readonly IReportImageStorage? _images;
    private readonly ILogger<ReportService>? _logger;
    private readonly IViolationBehaviorRepository? _behaviors;
    private readonly CredibilityAccessPolicy? _credibilityPolicy;
    private readonly IReportModerationClient? _moderation;
    private readonly ICredibilityAccessService? _credibilityAccess;

    public ReportService(
        IReportRepository reportRepository,
        ICommentRepository commentRepository,
        TimeProvider timeProvider,
        IUserRepository users, ISosRequestRepository? sos = null, IReportImageStorage? images = null, ILogger<ReportService>? logger = null, IViolationBehaviorRepository? behaviors = null, IReportAccessContext? access = null, IEmailSender? emails = null, INotificationRealtimePublisher? notificationRealtime = null,
        CredibilityAccessPolicy? credibilityPolicy = null,
        IReportModerationClient? moderation = null,
        ICredibilityAccessService? credibilityAccess = null)
    {
        _reportRepository = reportRepository; _access = access; _emails = emails; _notificationRealtime = notificationRealtime;
        _commentRepository = commentRepository;
        _timeProvider = timeProvider;
        _users = users; _sos = sos; _images = images; _logger = logger; _behaviors = behaviors;
        _credibilityPolicy = credibilityPolicy;
        _moderation = moderation;
        _credibilityAccess = credibilityAccess;
    }

    public async Task<ReportSubjectsResponse> GetSubjectsAsync(ReportSubjectsRequest request, CancellationToken cancellationToken)
    {
        ValidatePage(request.Page, request.PageSize);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim().ToLowerInvariant();
        if (search?.Length > 200) throw new ArgumentException("Search cannot exceed 200 characters.");
        var role = string.IsNullOrWhiteSpace(request.Role) ? null : request.Role.Trim();
        if (role is not null && !new[] { "Customer", "Supporter", "Administrator", "Dispatcher", "MapModerator", "Unassigned" }.Contains(role))
            throw new ArgumentException("Report subject role is invalid.");
        var view = request.View?.Trim().ToLowerInvariant();
        if (view is not ("active" or "valid" or "reviewed")) throw new ArgumentException("Report view must be active, reviewed or valid.");
        var (items, total) = await _reportRepository.GetSubjectsAsync(search, role, request.Page, request.PageSize, cancellationToken, view);
        return new(items.Select(r => new ReportSubjectResponse(r.SubjectId, r.AccountType, r.Code, r.FullName,
            r.Email, r.Role, r.ReportCount, r.PendingCount, r.ReviewingCount, r.LastReportedAt)).ToArray(), total,
            request.Page, request.PageSize, (int)Math.Ceiling((double)total / request.PageSize));
    }
    public async Task<ReportListResponse> GetSubjectReportsAsync(string accountType, Guid subjectId, SubjectReportsRequest request, CancellationToken cancellationToken)
    {
        ValidatePage(request.Page, request.PageSize);
        accountType = accountType.Trim().ToLowerInvariant();
        if (accountType is not ("user" or "staff" or "unassigned") || (accountType == "unassigned" ? subjectId != Guid.Empty : subjectId == Guid.Empty))
            throw new ArgumentException("Report subject is invalid.");
        var status = string.IsNullOrWhiteSpace(request.Status) || request.Status == "all" ? null
            : request.Status is "active" or "reviewed" ? request.Status : NormalizeReportStatus(request.Status, true);
        var (items, count) = await _reportRepository.GetSubjectReportsAsync(accountType, subjectId, status, request.Page, request.PageSize, cancellationToken);
        return MapList(items, count, request.Page, request.PageSize);
    }
    private static void ValidatePage(int page, int pageSize)
    {
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100)
            throw new ArgumentException("Page must be between 1 and 1000000; pageSize must be between 1 and 100.");
    }

    public async Task<ReportParticipantProfileResponse> GetParticipantProfileAsync(Guid reportId, string participant, CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty) throw new ArgumentException("A report identifier is required.");
        if (participant is not ("reporter" or "reviewer" or "reported")) throw new ArgumentException("Report participant must be reporter, reviewer or reported.");
        var profile = await _reportRepository.GetParticipantAsync(reportId, participant, cancellationToken)
            ?? throw new KeyNotFoundException("This report participant profile is unavailable.");
        var status = profile.Status.ToLowerInvariant() switch { "active" => "Active", "suspended" or "suspend" => "Suspended", _ => "Inactive" };
        var role = profile.AccountType == "user" && profile.Role == "Customer" ? "User" : profile.Role;
        return new(profile.Id, profile.AccountType, profile.FullName, profile.AvatarUrl, role, profile.Address, profile.IsVerified, status);
    }

    public async Task<ReportTargetResponse> GetTargetAsync(Guid reportId, CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty) throw new ArgumentException("A report identifier is required.");
        var report = await _reportRepository.GetDetailAsync(reportId, cancellationToken)
            ?? throw new KeyNotFoundException("Report not found.");
        return await ToTargetWithSosContextAsync(report, cancellationToken);
    }

    public async Task<ReportDetailResponse> GetByIdAsync(Guid reportId, CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty) throw new ArgumentException("A report identifier is required.");
        var report = await _reportRepository.GetDetailAsync(reportId, cancellationToken)
            ?? throw new KeyNotFoundException("Report not found.");
        var context = await _reportRepository.GetPenaltyContextAsync(reportId, cancellationToken);
        var target = await ToTargetWithSosContextAsync(report, cancellationToken);
        var history = await _reportRepository.GetStatusHistoryAsync(reportId, cancellationToken);
        var behavior = context?.BehaviorId is Guid behaviorId && _behaviors is not null
            ? await _behaviors.GetByIdAsync(behaviorId, cancellationToken: cancellationToken) : null;
        var analysis = await _reportRepository.GetAiAnalysisAsync(reportId, cancellationToken);
        var canReopen = report.Status == "invalid" && report.ReviewedByStaffId is null
            && analysis?.Recommendation == "reject";
        return new(new(report.ReportId, target.Type, target.Id, report.Reason, report.Status,
            report.ReporterUserId, report.ReporterUser.FullName, report.CreatedAt,
            report.ReviewedByStaffId, report.ReviewNote, report.ReviewedAt), target,
            report.ReviewedByStaff?.FullName ?? (report.ReviewedAt.HasValue && report.ReviewedByStaffId is null ? "System" : null), CanReview(report) ? (canReopen ? ["pending"] : NextStatuses(report.Status)) : [],
            history.Select(ToHistory).ToArray(), report.ImageUrl, context?.CanDeductCredibility ?? false, context?.BehaviorId, ToPenalty(context?.Penalty))
        {
            ReportedBehaviorName = behavior?.BehaviorName,
            AiAnalysis = analysis is null ? null : new(analysis.MatchScore, analysis.Confidence,
                analysis.SufficientEvidence, GetEnglishAssessmentExplanation(analysis), analysis.ModelVersion,
                analysis.Recommendation, analysis.CreatedAt)
        };
    }

    private static string GetEnglishAssessmentExplanation(ReportAiAnalysisData analysis)
    {
        if (!analysis.SufficientEvidence)
            return "The supplied record does not contain enough evidence to assess the allegation.";

        // Older results can contain Vietnamese free text. Summarize their stored assessment in English.
        return ReportModerationFindings.GetExplanation(analysis.FindingCode) ?? (analysis.Recommendation switch
        {
            "confirm" => "The stored assessment found strong support for the reported behavior.",
            "reject" => "The stored assessment found little support for the reported behavior.",
            _ => "The stored assessment recommends staff review of the available evidence."
        });
    }

    public async Task<UpdatedReportStatusResponse> UpdateStatusAsync(Guid reportId, Guid reviewerStaffId,
        UpdateReportStatusRequest request, CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty || reviewerStaffId == Guid.Empty)
            throw new ArgumentException("Report and reviewer identifiers are required.");
        ArgumentNullException.ThrowIfNull(request);
        if (_access is not null)
        {
            var reviewTarget = await _reportRepository.GetDetailAsync(reportId, cancellationToken)
                ?? throw new KeyNotFoundException("Report not found.");
            if (!CanReview(reviewTarget)) throw new ForbiddenException("Your role cannot process this report type.");
        }
        var status = NormalizeReportStatus(request.Status, allowPending: true);
        var expected = NormalizeReportStatus(request.ExpectedStatus, allowPending: true);
        if (request.ExpectedReviewedAt is DateTime timestamp && timestamp.Kind != DateTimeKind.Utc)
            throw new ArgumentException("ExpectedReviewedAt must be a UTC timestamp ending in Z.");
        var note = request.ReviewNote?.Trim();
        if (note?.Length > 1000) throw new ArgumentException("Review note cannot exceed 1000 characters.");
        if (status is "valid" or "invalid" && string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("A review note is required when concluding a report.");
        var reopening = expected == "invalid" && status == "pending";
        if (reopening
            ? (await _reportRepository.GetAiAnalysisAsync(reportId, cancellationToken))?.Recommendation != "reject"
            : !NextStatuses(expected).Contains(status))
            throw new ConflictException("This report status transition is not allowed. Refresh the report before continuing.");
        if (request.BehaviorId == Guid.Empty || request.PenaltyId == Guid.Empty || request.ExpectedCredibilityDeduction < 0)
            throw new ArgumentException("Select a valid behavior and penalty.");
        if (status != "valid" && (request.BehaviorId.HasValue || request.PenaltyId.HasValue || request.ExpectedCredibilityDeduction.HasValue))
            throw new ArgumentException("A penalty can only be selected when marking a report as Valid.");
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var result = status == "valid"
            ? await _reportRepository.ConcludeValidAsync(reportId, reviewerStaffId, expected, request.ExpectedReviewedAt, note!, now,
                request.BehaviorId, request.PenaltyId, request.ExpectedCredibilityDeduction, cancellationToken)
            : await _reportRepository.UpdateStatusAsync(reportId, reviewerStaffId, expected, request.ExpectedReviewedAt, status,
                string.IsNullOrEmpty(note) ? null : note, now, cancellationToken);
        if (result.Outcome == ReportStatusWriteOutcome.NotFound) throw new KeyNotFoundException("Report not found.");
        if (result.Outcome == ReportStatusWriteOutcome.Conflict)
            throw new ConflictException("This report has already been updated by another reviewer. Refresh before continuing.");
        var report = result.Report ?? throw new InvalidOperationException("Report update did not return a result.");
        // The report and all penalty effects have committed. Delivery failures cannot undo that decision.
        if (result.Penalty is { AlreadyApplied: false } applied)
        {
            if (applied.Notice is { } notice && _notificationRealtime is not null)
            {
                try { await _notificationRealtime.PublishToUserAsync(notice.NotificationRecipients.Single().AppUserId!.Value, notice.ToQueuedResponse(), cancellationToken); }
                catch (Exception) { _logger?.LogWarning("Report penalty was saved but its realtime notification could not be delivered."); }
            }
            if (applied.BanEmail is { } ban && _emails is not null)
            {
                try { await _emails.SendEmailAsync(ban.Email, ban.Scheduled ? "Community SOS - Account suspension scheduled" : "Community SOS - Account suspended", AccountSuspensionEmail.Format(ban), cancellationToken); }
                catch (Exception) { _logger?.LogWarning("Account suspension was saved but its email could not be delivered."); }
            }
        }
        return new(report.ReportId, report.Status, report.ReviewedByStaffId!.Value,
            report.ReviewNote, report.ReviewedAt!.Value, ToPenalty(result.Penalty));
    }

    private bool CanReview(Report report) => _access?.StaffRole switch
    {
        "Administrator" => report.CommentId != null,
        "MapModerator" => report.CommentId == null && report.SosRequestId == null && (report.CheckpointId != null || report.RouteId != null || report.ZoneId != null),
        "Dispatcher" => (report.SosRequestId != null || report.ReportedAppUserId != null) && report.CommentId == null,
        null => _access is null,
        _ => false
    };
    private static ReportPenaltySummary? ToPenalty(ReportPenaltyData? data) => data is null ? null
        : new(data.ViolationRecordId, data.DeductedPoints, data.BalanceAfter, data.AlreadyApplied, data.SkippedReason, data.SupportDeductedPoints, data.SupportBalanceAfter,
            data.SuspensionMinutes, data.PermanentSuspension, data.SuspendedUntil, data.SuspendedFrom, data.AppealDeadline, data.AppealStatus);

    private static IReadOnlyList<string> NextStatuses(string status) => status switch
    {
        "pending" => ["valid", "invalid"],
        "reviewing" => ["valid", "invalid"],
        _ => []
    };

    private static ReportTargetResponse ToTarget(Report report)
    {
        var target = ToTargetSummary(report);
        return target with
        {
            RiskLevel = report.CommentId != null ? null : report.Checkpoint?.RiskLevel ?? report.Route?.RiskLevel ?? report.Zone?.RiskLevel ?? report.SosRequest?.DangerLevel,
            CreatedAt = report.Comment?.CreatedAt ?? report.Checkpoint?.CreatedAt ?? report.Route?.CreatedAt ?? report.Zone?.CreatedAt ?? report.SosRequest?.TriggeredAt ?? report.ReportedAppUser?.CreatedAt ?? report.ReportedStaff?.CreatedAt,
            UpdatedAt = report.Comment?.UpdatedAt ?? report.Checkpoint?.UpdatedAt ?? report.Route?.UpdatedAt ?? report.Zone?.UpdatedAt,
            HasImage = report.CommentId == null && (report.Checkpoint?.ImageFileName != null || report.Route?.ImageFileName != null)
        };
    }
    private static ReportTargetResponse ToTargetSummary(Report report)
    {
        if (report.CommentId is Guid commentId)
        {
            var comment = report.Comment;
            return new("comment", commentId, comment is not null, null, comment?.Content, comment?.Status,
                comment?.AuthorUserId, comment?.AuthorUser?.FullName,
                comment is null ? null : comment.CheckpointId.HasValue ? "checkpoint"
                    : comment.RouteId.HasValue ? "dangerous_route" : "danger_zone",
                comment?.CheckpointId ?? comment?.RouteId ?? comment?.ZoneId);
        }
        if (report.SosRequestId is Guid sosId)
            return new("sos", sosId, report.SosRequest is not null, "SOS request",
                report.SosRequest?.MessageSnapshot, report.SosRequest?.Status, report.SosRequest?.RequesterUserId,
                Latitude: report.SosRequest?.Location?.Y, Longitude: report.SosRequest?.Location?.X);
        if (report.CheckpointId is Guid checkpointId)
            return new("checkpoint", checkpointId, report.Checkpoint is not null,
                report.Checkpoint?.CheckpointName, report.Checkpoint?.Description, report.Checkpoint?.Status);
        if (report.RouteId is Guid routeId)
            return new("dangerous_route", routeId, report.Route is not null,
                report.Route?.RouteName, report.Route?.Description, report.Route?.Status);
        if (report.ZoneId is Guid zoneId)
            return new("danger_zone", zoneId, report.Zone is not null,
                report.Zone?.ZoneName, report.Zone?.Description, report.Zone?.Status);
        if (report.ReportedAppUserId is Guid userId)
            return new("app_user", userId, report.ReportedAppUser is not null,
                report.ReportedAppUser?.FullName, null, report.ReportedAppUser?.Status);
        if (report.ReportedStaffId is Guid staffId)
            return new("staff", staffId, report.ReportedStaff is not null,
                report.ReportedStaff?.FullName, null, report.ReportedStaff?.Status);
        throw new InvalidOperationException("Report target data is invalid.");
    }

    private async Task<ReportTargetResponse> ToTargetWithSosContextAsync(Report report, CancellationToken cancellationToken)
    {
        var target = ToTarget(report);
        if (report.ReportedAppUserId.HasValue &&
            await _reportRepository.GetSupporterReportSosIdAsync(report, cancellationToken) is Guid sosId)
            return target with { ParentType = "sos", ParentId = sosId };
        return target;
    }

    private static ReportStatusHistoryResponse ToHistory(SystemActivityLog log)
    {
        string? previous = null, status = null, note = null;
        // Historical comment-review records did not store previousStatus. Do not
        // invent it or expose raw audit metadata to the client.
        if (log.Metadata is not null)
        {
            using var data = JsonDocument.Parse(log.Metadata);
            var root = data.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("previousStatus", out var old) && old.ValueKind == JsonValueKind.String) previous = old.GetString();
                if (root.TryGetProperty("status", out var current) && current.ValueKind == JsonValueKind.String) status = current.GetString();
                if (root.TryGetProperty("reviewNote", out var text) && text.ValueKind == JsonValueKind.String) note = text.GetString();
            }
        }
        return new(log.ActivityLogId, previous, status ?? "unknown", log.ActorStaffId, note, log.CreatedAt);
    }

    public async Task<CreatedReportResponse> CreateAsync(Guid reporterUserId, CreateReportRequest request,
        CancellationToken cancellationToken)
    {
        if (reporterUserId == Guid.Empty) throw new UnauthorizedAccessException("A user account is required.");
        ArgumentNullException.ThrowIfNull(request);
        var targetType = NormalizeTargetType(request.TargetType, creating: true)!;
        if (request.TargetId == Guid.Empty) throw new ArgumentException("A report target identifier is required.");
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 1 or > 1000)
            throw new ArgumentException("Report reason must contain between 1 and 1000 characters.");
        var user = await _users.FirstOrDefaultAsync(u => u.AppUserId == reporterUserId, cancellationToken);
        if (user is null || user.Status != "active" || user.UserType is not ("Customer" or "Supporter"))
            throw new UnauthorizedAccessException("An active Customer or Supporter account is required.");

        ViolationBehavior? selectedBehaviorEntity = null;

        // Legacy mobile comment reporting remains reason-only. New report HTTP endpoints require BehaviorId.
        // Resolve the canonical name on the server; never trust a name submitted by a browser.
        if (request.BehaviorId is Guid behaviorId)
        {
            var behavior = behaviorId == Guid.Empty || _behaviors is null ? null
                : await _behaviors.GetByIdAsync(behaviorId, cancellationToken: cancellationToken);
            if (behavior is null || !behavior.IsActive)
                throw new ArgumentException("The selected violation behavior is unavailable. Refresh the list and select again.");
            selectedBehaviorEntity = behavior;
            reason = $"{behavior.BehaviorName.Trim()} - {reason}";
            if (reason.Length > 1000)
                throw new ArgumentException("The violation behavior and report reason together cannot exceed 1000 characters. Shorten your description.");
        }

        var parentType = targetType;
        var parentId = request.TargetId;
        ReportModerationTarget? moderationTarget = null;
        if (targetType == "comment")
        {
            var comment = await _commentRepository.FindPublishedAsync(request.TargetId, cancellationToken)
                ?? throw new KeyNotFoundException("The report target is unavailable.");
            if (comment.AuthorUserId == reporterUserId)
                throw new InvalidOperationException("You cannot report your own comment.");
            moderationTarget = new(targetType, request.TargetId, comment.Status, null, comment.Content);
            parentType = comment.CheckpointId.HasValue ? "checkpoint"
                : comment.RouteId.HasValue ? "dangerous_route" : "danger_zone";
            parentId = comment.CheckpointId ?? comment.RouteId ?? comment.ZoneId
                ?? throw new KeyNotFoundException("The report target is unavailable.");
        }
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var seriousSafetyReport = targetType == "sos"
            || string.Equals(selectedBehaviorEntity?.Severity, "critical", StringComparison.OrdinalIgnoreCase);
        if (targetType == "supporter")
        {
            if (user.UserType != "Customer")
                throw new UnauthorizedAccessException("Only the Customer who owns this SOS can report a Supporter.");
            if (selectedBehaviorEntity is null)
                throw new ArgumentException("Select a violation behavior before reporting a Supporter.");
            await _reportRepository.ResolveSupporterReportTargetAsync(reporterUserId, request.TargetId, now, cancellationToken);
        }
        else if (targetType == "sos")
        {
            var sos = _sos is null ? null : await _sos.GetByRequestIdAsync(request.TargetId, cancellationToken);
            if (sos is null) throw new KeyNotFoundException("The report target is unavailable.");
            if (sos.RequesterUserId == reporterUserId)
                throw new InvalidOperationException("You cannot report your own SOS request.");
            if (user.UserType != "Supporter" || !sos.RescueRequests.Any(r => r.SupporterUserId == reporterUserId && r.Status is "accepted" or "en_route" or "arrived" or "completed"))
                throw new UnauthorizedAccessException("Only a Supporter who participated in this rescue can report this SOS.");
            if (sos.Status != "resolved" && sos.TriggeredAt > now.AddMinutes(-15))
                throw new InvalidOperationException("You can report an SOS after it is resolved or 15 minutes after it was triggered.");
            // SOS messages, coordinates and rescue identities can contain sensitive information.
            moderationTarget = new(targetType, request.TargetId, sos.Status, sos.DangerLevel, null);
        }
        else
        {
            var target = await _commentRepository.FindTargetAsync(parentType, parentId, cancellationToken);
            if (target is null || target.Status != "approved")
                throw new KeyNotFoundException("The report target is unavailable.");
            if (targetType != "comment" && target.OwnerUserId == reporterUserId)
                throw new InvalidOperationException("You cannot report a map item you created.");
            moderationTarget ??= new(targetType, request.TargetId, target.Status, target.Name, target.Description);
        }
        if (targetType == "comment" && request.Image is not null)
            throw new ArgumentException("Comment reports do not accept an image.");

        var requestId = (request.ClientRequestId ?? Guid.NewGuid()).ToString("N");
        CredibilityAccessLease? lease = null;
        if (!seriousSafetyReport && _credibilityAccess is not null)
            lease = await _credibilityAccess.CheckAndReserveUsageAsync(
                reporterUserId, CredibilityFeatureCodes.ReportCreate, requestId, cancellationToken);
        else if (!seriousSafetyReport)
            await EnforceReportCredibilityAsync(user, false, now, cancellationToken);

        string? publicId = null;
        Report? report;
        try
        {
            string? imageUrl = null;
            if (request.Image is not null)
            {
                if (request.ImageSizeBytes is <= 0 or > 5 * 1024 * 1024)
                    throw new ArgumentException("Report image must be JPG or PNG and no larger than 5 MB.");
                await using var buffer = new MemoryStream();
                var chunk = new byte[81920];
                int read;
                while ((read = await request.Image.ReadAsync(chunk, cancellationToken)) > 0)
                {
                    if (buffer.Length + read > 5 * 1024 * 1024) throw new ArgumentException("Report image cannot exceed 5 MB.");
                    await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
                }
                if (buffer.Length != request.ImageSizeBytes) throw new ArgumentException("Report image size is invalid.");
                try { SOS.BLL.Validators.UpdateProfileRequestValidator.ValidateImage(buffer.ToArray(), request.ImageFileName ?? "", request.ImageContentType); }
                catch (RequestValidationException) { throw new ArgumentException("Report image content must match a JPG or PNG file."); }
                if (_images is null) throw new InvalidOperationException("Report image storage is unavailable.");
                publicId = $"reports/{reporterUserId:N}/{Guid.NewGuid():N}";
                buffer.Position = 0;
                imageUrl = await _images.UploadAsync(publicId, buffer, request.ImageFileName!, cancellationToken);
            }
            report = request.BehaviorId is Guid selectedBehavior
                ? await _reportRepository.CreateWithBehaviorAsync(reporterUserId, targetType, request.TargetId, reason, now, selectedBehavior, imageUrl, cancellationToken)
                : imageUrl is null
                ? await _reportRepository.CreateIfNoActiveReportAsync(reporterUserId, targetType, request.TargetId, reason, now, cancellationToken)
                : await _reportRepository.CreateWithImageIfNoActiveReportAsync(reporterUserId, targetType, request.TargetId, reason, now, imageUrl, cancellationToken);
            if (report is null) throw new InvalidOperationException("You already have an active report for this item.");
        }
        catch
        {
            if (publicId is not null && _images is not null)
            {
                try { await _images.DeleteAsync(publicId, CancellationToken.None); }
                catch (Exception) { _logger?.LogWarning("Could not clean up an uncommitted report image."); }
            }
            if (lease?.UsageReserved == true)
                await _credibilityAccess!.ReleaseUsageAsync(
                    reporterUserId, CredibilityFeatureCodes.ReportCreate, requestId, CancellationToken.None);
            throw;
        }

        if (lease?.UsageReserved == true)
        {
            try
            {
                await _credibilityAccess!.CompleteUsageAsync(
                    reporterUserId, CredibilityFeatureCodes.ReportCreate, requestId, CancellationToken.None);
            }
            catch (Exception)
            {
                _logger?.LogWarning("Report {ReportId} was saved but credibility usage could not be finalized.", report.ReportId);
            }
        }

        var submittedStatus = report.Status;
        var rejected = moderationTarget is not null && await AssessReportAsync(report.ReportId, request.Reason!.Trim(),
            selectedBehaviorEntity?.BehaviorName, moderationTarget, request.Image is not null);
        return new(report.ReportId, targetType, request.TargetId, rejected ? "invalid" : submittedStatus, report.CreatedAt);
    }

    private async Task<bool> AssessReportAsync(Guid reportId, string reason, string? behavior,
        ReportModerationTarget target, bool hasSubmittedImage)
    {
        if (_moderation is not { IsEnabled: true }) return false;

        // The report has committed. A client disconnect must not roll back the submission.
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        try
        {
            // SOS allegations and report images require staff to examine evidence that Gemini does not receive.
            var result = await _moderation.AnalyzeAsync(target.Type == "sos" ? "SOS report submitted" : reason,
                behavior, target, deadline.Token);
            var sufficientEvidence = result.SufficientEvidence && !string.IsNullOrWhiteSpace(behavior)
                && target.Type != "sos" && !hasSubmittedImage && !string.IsNullOrWhiteSpace(target.Content);
            var recommendation = !sufficientEvidence ? "review"
                : result.MatchScore < 50 ? "reject"
                : result.MatchScore >= 95 ? "confirm" : "review";
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            now = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
            return await _reportRepository.SaveAiAnalysisAsync(reportId, target,
                new(result.MatchScore, result.Confidence, sufficientEvidence, result.Explanation,
                    result.ModelVersion, recommendation, now) { FindingCode = result.FindingCode }, deadline.Token);
        }
        catch (Exception exception)
        {
            _logger?.LogWarning("AI moderation could not complete for report {ReportId} ({ErrorType}).",
                reportId, exception.GetType().Name);
            return false;
        }
    }

    public async Task<ReportSubmissionAccessResponse> GetSubmissionAccessAsync(
        Guid reporterUserId,
        CancellationToken cancellationToken)
    {
        if (reporterUserId == Guid.Empty)
            throw new UnauthorizedAccessException("A user account is required.");

        var user = await _users.FirstOrDefaultAsync(
            item => item.AppUserId == reporterUserId,
            cancellationToken);
        if (user is null || user.Status != "active" || user.UserType is not ("Customer" or "Supporter"))
            throw new UnauthorizedAccessException("An active Customer or Supporter account is required.");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var decision = _credibilityAccess is not null
            ? await _credibilityAccess.CheckAsync(reporterUserId, CredibilityFeatureCodes.ReportCreate, cancellationToken)
            : (_credibilityPolicy ?? new CredibilityAccessPolicy()).Evaluate(
                CredibilityFeatureCodes.ReportCreate,
                user.CredibilityScore,
                AccountSuspensionState.IsSuspended(user, now),
                AccountSuspensionState.IsActive(user, now));

        if (!decision.IsAllowed)
        {
            return new ReportSubmissionAccessResponse(
                user.CredibilityScore,
                decision.CurrentLevel.ToString(),
                decision.AccessMode,
                false,
                0,
                0,
                0,
                0,
                false,
                true,
                decision.Message);
        }

        var limited = decision.AccessMode is CredibilityAccessModes.Limit or CredibilityAccessModes.LimitReview;
        var limit = decision.MaxUsage ?? (limited ? CredibilityReportLimits.RestrictedLimitPerHour : CredibilityReportLimits.StandardLimitPerMinute);
        var windowMinutes = decision.WindowMinutes ?? (limited
            ? CredibilityReportLimits.RestrictedWindowMinutes : CredibilityReportLimits.StandardWindowMinutes);
        var used = decision.RemainingUsage.HasValue
            ? Math.Max(0, limit - decision.RemainingUsage.Value)
            : await _reportRepository.CountCreatedByReporterSinceAsync(
                reporterUserId, now.AddMinutes(-windowMinutes), cancellationToken);

        return new ReportSubmissionAccessResponse(
            user.CredibilityScore,
            decision.CurrentLevel.ToString(),
            decision.AccessMode,
            true,
            limit,
            used,
            Math.Max(0, limit - used),
            windowMinutes,
            decision.RequiresReview,
            true,
            decision.Message);
    }

    private async Task EnforceReportCredibilityAsync(
        AppUser user,
        bool isSeriousSafetyReport,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (_credibilityPolicy is null || isSeriousSafetyReport) return;

        var suspended = AccountSuspensionState.IsSuspended(user, now);
        var decision = _credibilityPolicy.Evaluate(
            CredibilityFeatureCodes.ReportCreate,
            user.CredibilityScore,
            suspended,
            AccountSuspensionState.IsActive(user, now));
        if (!decision.IsAllowed)
            CredibilityAccessPolicy.EnsureAllowed(decision, suspended);

        var limited = decision.AccessMode is CredibilityAccessModes.Limit
            or CredibilityAccessModes.LimitReview;
        var windowMinutes = decision.WindowMinutes ?? (limited
            ? CredibilityReportLimits.RestrictedWindowMinutes
            : CredibilityReportLimits.StandardWindowMinutes);
        var windowStart = now.AddMinutes(-windowMinutes);
        var limit = decision.MaxUsage ?? (limited
            ? CredibilityReportLimits.RestrictedLimitPerHour
            : CredibilityReportLimits.StandardLimitPerMinute);
        var recentCount = await _reportRepository.CountCreatedByReporterSinceAsync(
            user.AppUserId,
            windowStart,
            cancellationToken);
        if (recentCount < limit) return;

        var denied = decision with
        {
            IsAllowed = false,
            AccessMode = CredibilityAccessModes.RateLimit,
            Message = $"Accounts at this credibility level can submit at most {limit} reports " +
                $"per rolling {windowMinutes} minutes. Try again later."
        };
        throw new CredibilityAccessException(CredibilityAccessErrorCodes.RateLimited, denied);
    }

    public async Task<ReportListResponse> GetAsync(ReportListRequest request, CancellationToken cancellationToken)
    {
        var type = NormalizeTargetType(request.TargetType, creating: false);
        var status = string.IsNullOrWhiteSpace(request.Status) ? null
            : NormalizeReportStatus(request.Status, allowPending: true);
        if (request.TargetId == Guid.Empty || (request.TargetId.HasValue && type is null))
            throw new ArgumentException("A non-empty targetId requires targetType.");
        if (request.Page is < 1 or > 1_000_000 || request.PageSize is < 1 or > 100)
            throw new ArgumentException("Page must be between 1 and 1000000; pageSize must be between 1 and 100.");
        var (items, count) = await _reportRepository.GetReportsAsync(type, request.TargetId, status,
            request.Page, request.PageSize, cancellationToken);
        return MapList(items, count, request.Page, request.PageSize);
    }

    private static ReportListResponse MapList(IReadOnlyList<ReportListData> items, int count, int page, int pageSize)
    {
        return new(items.Select(item =>
        {
            var targetType = item.CheckpointId.HasValue ? "checkpoint" : item.RouteId.HasValue ? "dangerous_route"
                : item.ZoneId.HasValue ? "danger_zone" : item.CommentId.HasValue ? "comment"
                : item.SosRequestId.HasValue ? "sos" : item.ReportedAppUserId.HasValue ? "app_user" : "staff";
            var id = item.CheckpointId ?? item.RouteId ?? item.ZoneId ?? item.CommentId
                ?? item.SosRequestId ?? item.ReportedAppUserId ?? item.ReportedStaffId
                ?? throw new InvalidOperationException("Report target data is invalid.");
            return new ReportListItemResponse(item.ReportId, targetType, id, item.Reason, item.Status,
                item.ReporterUserId, item.ReporterName, item.CreatedAt, item.ReviewedByStaffId,
                item.ReviewNote, item.ReviewedAt);
        }).ToArray(), count, page, pageSize,
            (int)Math.Ceiling((double)count / pageSize));
    }

    private static string? NormalizeTargetType(string? value, bool creating) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" when !creating => null,
        "supporter" when creating => "supporter",
        "sos" => "sos",
        "checkpoint" => "checkpoint",
        "dangerous_route" => "dangerous_route",
        "danger_zone" => "danger_zone",
        "comment" => "comment",
        "app_user" when !creating => "app_user",
        "staff" when !creating => "staff",
        _ => throw new ArgumentException(creating
            ? "Supported report targets are checkpoint, dangerous_route, danger_zone, sos, comment and supporter."
            : "Report target type is invalid.")
    };

    public async Task<CommentReportResponse> CreateCommentReportAsync(
        Guid reporterUserId,
        Guid commentId,
        string reason,
        CancellationToken cancellationToken)
    {
        var report = await CreateAsync(reporterUserId, new("comment", commentId, reason), cancellationToken);
        return new CommentReportResponse(report.ReportId, commentId, report.Status, report.CreatedAt);
    }

    public async Task<CommentReportListResponse> GetCommentReportsAsync(
        CommentReportListRequest request,
        CancellationToken cancellationToken)
    {
        var status = NormalizeReportStatus(request.Status, allowPending: true);
        var page = request.Page is < 1 or > 1_000_000 ? 1 : request.Page;
        var pageSize = request.PageSize <= 0 ? 20 : Math.Min(request.PageSize, 100);
        var (items, totalCount) = await _reportRepository.GetCommentReportsAsync(
            request.CommentId,
            status,
            page,
            pageSize,
            cancellationToken);
        return new CommentReportListResponse(
            items.Select(item => new CommentReportListItemResponse(
                item.ReportId,
                item.CommentId,
                item.Reason,
                item.Status,
                item.ReporterUserId,
                item.ReporterName,
                item.CommentAuthorUserId,
                item.CommentAuthorName,
                item.CommentContent,
                item.CheckpointId != null ? "checkpoint" : item.RouteId != null ? "dangerous_route" : "danger_zone",
                item.CheckpointId ?? item.RouteId ?? item.ZoneId!.Value,
                item.CreatedAt,
                item.ReviewedByStaffId,
                item.ReviewNote,
                item.ReviewedAt)).ToArray(),
            totalCount,
            page,
            pageSize,
            totalCount == 0 ? 0 : (int)Math.Ceiling((double)totalCount / pageSize),
            status);
    }

    public async Task ReviewCommentReportAsync(
        Guid reportId,
        Guid reviewerStaffId,
        ReviewCommentReportRequest request,
        CancellationToken cancellationToken)
    {
        if (reportId == Guid.Empty || reviewerStaffId == Guid.Empty)
            throw new ArgumentException("Report and reviewer identifiers are required.");
        ArgumentNullException.ThrowIfNull(request);
        var report = await _reportRepository.GetDetailAsync(reportId, cancellationToken);
        if (report?.CommentId is null)
            throw new KeyNotFoundException("Report not found.");
        await UpdateStatusAsync(reportId, reviewerStaffId,
            new(request.Status, request.ExpectedStatus ?? "", request.ExpectedReviewedAt, request.ReviewNote, request.BehaviorId, request.PenaltyId), cancellationToken);
    }

    private static string NormalizeReportStatus(string? value, bool allowPending) => value?.Trim().ToLowerInvariant() switch
    {
        "pending" when allowPending => "pending",
        "reviewing" when allowPending => "reviewing",
        "valid" => "valid",
        "invalid" => "invalid",
        _ => throw new ArgumentException("Report status is invalid.")
    };
}
