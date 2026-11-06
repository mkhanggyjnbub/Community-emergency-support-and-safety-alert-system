using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.Options;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class CommentService : ICommentService
{
    private readonly ICommentRepository _repository;
    private readonly ICommentRateLimitStore _rateLimitStore;
    private readonly CommentRateLimitOptions _rateLimitOptions;
    private readonly ICommentRealtimePublisher? _realtimePublisher;
    private readonly TimeProvider _timeProvider;

    public CommentService(
        ICommentRepository repository,
        ICommentRateLimitStore rateLimitStore,
        IOptions<CommentRateLimitOptions> rateLimitOptions,
        TimeProvider? timeProvider = null,
        ICommentRealtimePublisher? realtimePublisher = null)
    {
        _repository = repository;
        _rateLimitStore = rateLimitStore;
        _rateLimitOptions = rateLimitOptions.Value;
        _realtimePublisher = realtimePublisher;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<CommentListResponse> GetAsync(
        CommentListRequest request,
        Guid? actorId,
        string? actorRole,
        CancellationToken cancellationToken)
    {
        var targetType = NormalizeTargetType(request.TargetType);
        ValidateTargetId(request.TargetId);
        var page = request.Page is < 1 or > 1_000_000 ? 1 : request.Page;
        var pageSize = request.PageSize <= 0 ? 10 : Math.Min(request.PageSize, 50);
        var sort = NormalizeSort(request.Sort);
        var canModerate = IsRole(actorRole, "MapModerator");
        await RequireVisibleTargetAsync(
            targetType,
            request.TargetId,
            canModerate,
            cancellationToken);
        var (items, totalCount) = await _repository.GetPublishedAsync(
            targetType,
            request.TargetId,
            page,
            pageSize,
            sort == "oldest",
            cancellationToken);
        var canReport = IsRole(actorRole, "Customer") || IsRole(actorRole, "Supporter");
        return new CommentListResponse(
            items.Select(item => ToResponse(item, actorId, canModerate, canReport,
                IsRole(actorRole, "Administrator"))).ToArray(),
            totalCount,
            page,
            pageSize,
            totalCount == 0 ? 0 : (int)Math.Ceiling((double)totalCount / pageSize),
            sort);
    }

    public async Task<CommentResponse> CreateAsync(
        Guid authorUserId,
        CreateCommentRequest request,
        CancellationToken cancellationToken)
    {
        if (authorUserId == Guid.Empty) throw new UnauthorizedAccessException("A user account is required.");
        var targetType = NormalizeTargetType(request.TargetType);
        ValidateTargetId(request.TargetId);
        var content = NormalizeContent(request.Content);
        await RequirePublicTargetAsync(targetType, request.TargetId, cancellationToken);
        if (request.ParentCommentId is Guid parentId &&
            !await _repository.ParentBelongsToTargetAsync(parentId, targetType, request.TargetId, cancellationToken))
        {
            throw new ArgumentException("The parent comment does not belong to this map item.");
        }
        var now = _timeProvider.GetUtcNow();
        var contentHash = ComputeDuplicateHash(content);
        var recentContents = await _repository.GetRecentContentsAsync(
            authorUserId,
            targetType,
            request.TargetId,
            now.UtcDateTime.AddSeconds(-_rateLimitOptions.DuplicateWindowSeconds),
            cancellationToken);
        if (recentContents.Any(item => ComputeDuplicateHash(item) == contentHash))
        {
            throw new DuplicateCommentException();
        }

        var rateLimit = await _rateLimitStore.TryReserveAsync(
            new CommentRateLimitRequest(
                authorUserId,
                targetType,
                request.TargetId,
                contentHash,
                _rateLimitOptions.CooldownSeconds,
                _rateLimitOptions.ShortTermLimit,
                _rateLimitOptions.ShortTermWindowSeconds,
                _rateLimitOptions.DailyLimit,
                _rateLimitOptions.DailyWindowSeconds,
                _rateLimitOptions.LocationLimit,
                _rateLimitOptions.LocationWindowSeconds,
                _rateLimitOptions.DuplicateWindowSeconds),
            cancellationToken);
        if (rateLimit.Outcome == CommentRateLimitOutcome.Unavailable)
            throw new CommentRateLimitUnavailableException();
        if (rateLimit.Outcome == CommentRateLimitOutcome.Duplicate)
            throw new DuplicateCommentException();
        if (rateLimit.Outcome == CommentRateLimitOutcome.RateLimited)
            throw new CommentRateLimitExceededException(rateLimit.RetryAfterSeconds);
        var reservation = rateLimit.Reservation
            ?? throw new CommentRateLimitUnavailableException();

        CommentData created;
        try
        {
            created = await _repository.CreateAsync(
                authorUserId,
                targetType,
                request.TargetId,
                request.ParentCommentId,
                content,
                now.UtcDateTime,
                cancellationToken);
        }
        catch
        {
            await _rateLimitStore.ReleaseAsync(reservation, CancellationToken.None);
            throw;
        }
        if (_realtimePublisher is not null)
        {
            await _realtimePublisher.PublishCreatedAsync(
                new CommentCreatedRealtimeEvent(
                    Guid.CreateVersion7(),
                    targetType,
                    request.TargetId,
                    created.CommentId,
                    _timeProvider.GetUtcNow().UtcDateTime),
                CancellationToken.None);
        }
        return ToResponse(
            created,
            authorUserId,
            canModerate: false,
            canReport: true,
            cooldownSeconds: _rateLimitOptions.CooldownSeconds);
    }

    public async Task<string> RequireRealtimeAccessAsync(
        string targetType,
        Guid targetId,
        string actorRole,
        CancellationToken cancellationToken)
    {
        var normalizedTargetType = NormalizeTargetType(targetType);
        ValidateTargetId(targetId);
        var canModerate = IsRole(actorRole, "MapModerator");
        if (!canModerate && !IsRole(actorRole, "Customer") && !IsRole(actorRole, "Supporter"))
            throw new UnauthorizedAccessException("This account cannot subscribe to comment updates.");
        await RequireVisibleTargetAsync(
            normalizedTargetType,
            targetId,
            canModerate,
            cancellationToken);
        return normalizedTargetType;
    }

    public async Task DeleteAsync(
        Guid commentId,
        Guid actorId,
        string actorRole,
        bool isStaff,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (commentId == Guid.Empty || actorId == Guid.Empty)
            throw new ArgumentException("Comment and actor identifiers are required.");
        var comment = await _repository.GetDeleteDataAsync(commentId, cancellationToken)
            ?? throw new KeyNotFoundException("Comment not found.");
        if (comment.Status != "published") throw new KeyNotFoundException("Comment not found.");
        var isModerator = isStaff && IsRole(actorRole, "MapModerator");
        var isOwner = !isStaff && comment.AuthorUserId == actorId &&
            (IsRole(actorRole, "Customer") || IsRole(actorRole, "Supporter"));
        if (!isModerator && !isOwner) throw new UnauthorizedAccessException("You cannot delete this comment.");
        var normalizedReason = reason?.Trim();
        if (isModerator && string.IsNullOrWhiteSpace(normalizedReason))
            throw new ArgumentException("A moderation reason is required.");
        if (normalizedReason?.Length > 1000)
            throw new ArgumentException("The deletion reason cannot exceed 1000 characters.");
        var deleted = await _repository.SoftDeleteAsync(
            commentId,
            isOwner ? actorId : null,
            isModerator ? actorId : null,
            normalizedReason,
            _timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
        if (!deleted) throw new KeyNotFoundException("Comment not found.");
        if (_realtimePublisher is not null)
        {
            await _realtimePublisher.PublishDeletedAsync(
                new CommentDeletedRealtimeEvent(
                    Guid.CreateVersion7(),
                    comment.TargetType,
                    comment.TargetId,
                    comment.CommentId,
                    _timeProvider.GetUtcNow().UtcDateTime),
                CancellationToken.None);
        }
    }

    private async Task RequirePublicTargetAsync(string targetType, Guid targetId, CancellationToken cancellationToken)
    {
        var target = await _repository.FindTargetAsync(targetType, targetId, cancellationToken)
            ?? throw new KeyNotFoundException("Map item not found.");
        if (!string.Equals(target.Status, "approved", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Map item not found.");
    }

    private async Task RequireVisibleTargetAsync(
        string targetType,
        Guid targetId,
        bool canModerate,
        CancellationToken cancellationToken)
    {
        var target = await _repository.FindTargetAsync(targetType, targetId, cancellationToken)
            ?? throw new KeyNotFoundException("Map item not found.");
        if (!canModerate &&
            !string.Equals(target.Status, "approved", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Map item not found.");
    }

    private static CommentResponse ToResponse(
        CommentData item,
        Guid? actorId,
        bool canModerate,
        bool canReport,
        bool canReviewReports = false,
        int? cooldownSeconds = null)
    {
        var targetType = item.CheckpointId != null ? "checkpoint" : item.RouteId != null ? "dangerous_route" : "danger_zone";
        var targetId = item.CheckpointId ?? item.RouteId ?? item.ZoneId!.Value;
        var isOwner = actorId.HasValue && actorId.Value == item.AuthorUserId;
        return new CommentResponse(
            item.CommentId,
            targetType,
            targetId,
            item.ParentCommentId,
            item.Content,
            new CommentAuthorResponse(item.AuthorUserId, item.AuthorName, item.AuthorAvatarUrl, item.AuthorUserType),
            item.CreatedAt,
            item.UpdatedAt,
            canModerate || (canReport && isOwner),
            canReport && actorId.HasValue && !isOwner && !canModerate,
            canReviewReports ? item.PendingReportCount : 0,
            cooldownSeconds);
    }

    private static string NormalizeContent(string? value)
    {
        var content = value?.Normalize(NormalizationForm.FormC).Trim() ?? string.Empty;
        if (content.Length is < 1 or > 1000)
            throw new ArgumentException("Comment content must contain between 1 and 1000 characters.");
        return content;
    }

    private static string ComputeDuplicateHash(string value)
    {
        var builder = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var rune in value.Normalize(NormalizationForm.FormKC).EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category == UnicodeCategory.Format) continue;
            if (Rune.IsWhiteSpace(rune))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(rune.ToString().ToUpperInvariant());
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())))
            .ToLowerInvariant();
    }

    private static string NormalizeTargetType(string? value) => value?.Trim().ToLowerInvariant().Replace('-', '_') switch
    {
        "checkpoint" => "checkpoint",
        "dangerous_route" or "route" => "dangerous_route",
        "danger_zone" or "zone" => "danger_zone",
        _ => throw new ArgumentException("Target type must be checkpoint, dangerous_route, or danger_zone.")
    };

    private static string NormalizeSort(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" or "newest" => "newest",
        "oldest" => "oldest",
        _ => throw new ArgumentException("Sort must be newest or oldest.")
    };

    private static void ValidateTargetId(Guid targetId)
    {
        if (targetId == Guid.Empty) throw new ArgumentException("Target identifier is required.");
    }

    private static bool IsRole(string? actual, string expected) =>
        string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
}
