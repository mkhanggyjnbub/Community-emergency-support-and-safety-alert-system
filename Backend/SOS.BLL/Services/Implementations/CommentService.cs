using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.Options;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Services.Implementations;

public sealed class CommentService : ICommentService
{
    private readonly ICommentRepository _repository;
    private readonly ICommentModerationClient _moderationClient;
    private readonly ICommentRateLimitStore _rateLimitStore;
    private readonly CommentRateLimitOptions _rateLimitOptions;
    private readonly ICommentRealtimePublisher? _realtimePublisher;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CommentService>? _logger;
    private readonly ICommentRateLimitCompletionQueue? _completionQueue;
    private readonly int _renewRetryCount;
    private readonly TimeSpan _renewRetryDelay;

    public CommentService(
        ICommentRepository repository,
        ICommentRateLimitStore rateLimitStore,
        IOptions<CommentRateLimitOptions> rateLimitOptions,
        ICommentModerationClient moderationClient,
        TimeProvider? timeProvider = null,
        ICommentRealtimePublisher? realtimePublisher = null,
        ILogger<CommentService>? logger = null,
        ICommentRateLimitCompletionQueue? completionQueue = null,
        IOptions<RedisOptions>? redisOptions = null)
    {
        _repository = repository;
        _moderationClient = moderationClient;
        _rateLimitStore = rateLimitStore;
        _rateLimitOptions = rateLimitOptions.Value;
        _realtimePublisher = realtimePublisher;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
        _completionQueue = completionQueue;
        var redisSettings = redisOptions?.Value ?? new RedisOptions();
        _renewRetryCount = redisSettings.TransientRetryCount;
        _renewRetryDelay = TimeSpan.FromMilliseconds(redisSettings.TransientRetryDelayMilliseconds);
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
        if (CommentLocalFilter.IsBlocked(content))
            throw new InvalidCommentInputException("Comment cannot contain links or prohibited language.");
        var target = await RequirePublicTargetAsync(targetType, request.TargetId, cancellationToken);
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

        var rateLimitRequest = new CommentRateLimitRequest(
            authorUserId,
            targetType,
            request.TargetId,
            contentHash,
            _rateLimitOptions.CooldownSeconds,
            _rateLimitOptions.ShortTermLimit,
            _rateLimitOptions.ShortTermWindowSeconds,
            _rateLimitOptions.DuplicateWindowSeconds,
            _rateLimitOptions.MaxRetryAfterSeconds,
            _rateLimitOptions.DailyLimit,
            _rateLimitOptions.DailyWindowSeconds,
            _rateLimitOptions.PerTargetLimit,
            _rateLimitOptions.PerTargetWindowSeconds);
        var rateLimit = await _rateLimitStore.TryReserveAsync(rateLimitRequest, cancellationToken);
        if (rateLimit.Outcome == CommentRateLimitOutcome.Duplicate)
        {
            recentContents = await _repository.GetRecentContentsAsync(
                authorUserId,
                targetType,
                request.TargetId,
                now.UtcDateTime.AddSeconds(-_rateLimitOptions.DuplicateWindowSeconds),
                cancellationToken);
            if (recentContents.Any(item => ComputeDuplicateHash(item) == contentHash))
                throw new DuplicateCommentException();
            var removed = await _rateLimitStore.RemoveDuplicateAsync(
                authorUserId, targetType, request.TargetId, contentHash, cancellationToken);
            if (!removed) throw new CommentRateLimitUnavailableException();
            rateLimit = await _rateLimitStore.TryReserveAsync(rateLimitRequest, cancellationToken);
        }
        if (rateLimit.Outcome == CommentRateLimitOutcome.Unavailable)
            throw new CommentRateLimitUnavailableException();
        if (rateLimit.Outcome == CommentRateLimitOutcome.Duplicate)
            throw new DuplicateCommentException();
        if (rateLimit.Outcome == CommentRateLimitOutcome.RateLimited)
            throw new CommentRateLimitExceededException(rateLimit.RetryAfterSeconds);
        var reservation = rateLimit.Reservation
            ?? throw new CommentRateLimitUnavailableException();

        using var operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var stopRenewal = new CancellationTokenSource();
        var renewal = RenewReservationAsync(reservation, operation, stopRenewal.Token);
        var persisted = false;
        CommentData created;
        try
        {
            CommentModerationAnalysis? moderation;
            try
            {
                moderation = await _moderationClient.AnalyzeAsync(
                    new CommentModerationRequest(content, targetType, target.Name, target.Description), operation.Token);
            }
            catch (OperationCanceledException) when (!operation.IsCancellationRequested)
            {
                _logger?.LogWarning("Comment moderation timed out.");
                moderation = null;
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or IOException)
            {
                _logger?.LogError(exception, "Comment moderation failed.");
                moderation = null;
            }
            operation.Token.ThrowIfCancellationRequested();
            var renewalResult = await RenewWithRetryAsync(reservation, operation.Token);
            if (renewalResult != CommentRateLimitRenewalOutcome.Renewed)
                throw new CommentRateLimitUnavailableException();
            created = await _repository.CreateAsync(
                authorUserId,
                targetType,
                request.TargetId,
                request.ParentCommentId,
                content,
                _timeProvider.GetUtcNow().UtcDateTime,
                moderation,
                operation.Token);
            persisted = true;
            await CompletePersistedReservationAsync(reservation);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && operation.IsCancellationRequested)
        {
            if (!persisted) await _rateLimitStore.ReleaseAsync(reservation, CancellationToken.None);
            throw new CommentRateLimitUnavailableException();
        }
        catch
        {
            if (!persisted) await _rateLimitStore.ReleaseAsync(reservation, CancellationToken.None);
            throw;
        }
        finally
        {
            await stopRenewal.CancelAsync();
            await renewal;
        }
        if (_realtimePublisher is not null && created.Status == "published")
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

    private async Task RenewReservationAsync(
        CommentRateLimitReservation reservation, CancellationTokenSource operation, CancellationToken stopToken)
    {
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), _timeProvider, stopToken);
                var result = await RenewWithRetryAsync(reservation, stopToken);
                if (result == CommentRateLimitRenewalOutcome.Renewed) continue;
                _logger?.LogWarning(
                    "Comment reservation renewal ended with {Outcome}; cancelling creation before persistence.",
                    result);
                await operation.CancelAsync();
                return;
            }
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested) { }
    }

    private async Task<CommentRateLimitRenewalOutcome> RenewWithRetryAsync(
        CommentRateLimitReservation reservation,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var result = await _rateLimitStore.RenewAsync(reservation, cancellationToken);
            if (result.Outcome != CommentRateLimitRenewalOutcome.TemporarilyUnavailable
                || attempt >= _renewRetryCount)
                return result.Outcome;

            _logger?.LogWarning(
                "Redis comment renewal is temporarily unavailable; retrying while the 30-second lease has safety margin.");
            await Task.Delay(_renewRetryDelay, _timeProvider, cancellationToken);
        }
    }

    private async Task CompletePersistedReservationAsync(CommentRateLimitReservation reservation)
    {
        CommentRateLimitCompletionResult completion;
        try
        {
            completion = await _rateLimitStore.CompleteAsync(reservation, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger?.LogError(
                "Redis comment completion threw {ExceptionType} after PostgreSQL committed; queuing reconciliation.",
                exception.GetType().Name);
            completion = new(CommentRateLimitCompletionOutcome.TemporarilyUnavailable);
        }

        if (completion.Outcome is CommentRateLimitCompletionOutcome.Completed
            or CommentRateLimitCompletionOutcome.AlreadyCompleted)
            return;

        _logger?.LogCritical(
            "Redis comment completion is unconfirmed after PostgreSQL committed; queuing background reconciliation.");
        if (_completionQueue is null)
        {
            _logger?.LogCritical(
                "No Redis comment completion queue is registered; operator reconciliation is required.");
            return;
        }

        try
        {
            await _completionQueue.EnqueueAsync(reservation, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger?.LogCritical(
                "Could not queue Redis comment completion after PostgreSQL committed. ExceptionType={ExceptionType}.",
                exception.GetType().Name);
        }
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
        var duplicateRemoved = await _rateLimitStore.RemoveDuplicateAsync(
            comment.AuthorUserId,
            comment.TargetType,
            comment.TargetId,
            ComputeDuplicateHash(comment.Content),
            CancellationToken.None);
        if (!duplicateRemoved)
            _logger?.LogWarning(
                "The Redis duplicate key for deleted comment {CommentId} could not be removed immediately.",
                comment.CommentId);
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

    private async Task<CommentTargetData> RequirePublicTargetAsync(string targetType, Guid targetId, CancellationToken cancellationToken)
    {
        var target = await _repository.FindTargetAsync(targetType, targetId, cancellationToken)
            ?? throw new KeyNotFoundException("Map item not found.");
        if (!string.Equals(target.Status, "approved", StringComparison.OrdinalIgnoreCase))
            throw new KeyNotFoundException("Map item not found.");
        return target;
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
            item.Status == "published" && (canModerate || (canReport && isOwner)),
            item.Status == "published" && canReport && actorId.HasValue && !isOwner && !canModerate,
            canReviewReports ? item.PendingReportCount : 0,
            cooldownSeconds,
            item.Status);
    }

    private static string NormalizeContent(string? value)
    {
        var content = value?.Normalize(NormalizationForm.FormC).Trim() ?? string.Empty;
        if (content.Length is < 1 or > 1000)
            throw new InvalidCommentInputException();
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
