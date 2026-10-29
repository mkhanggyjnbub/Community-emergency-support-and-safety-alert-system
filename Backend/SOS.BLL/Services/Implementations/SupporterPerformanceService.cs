using SOS.BLL.DTOs.SupporterPerformance;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class SupporterPerformanceService(
    ISupporterPerformanceRepository repository,
    TimeProvider timeProvider) : ISupporterPerformanceService
{
    public async Task<SupportPointResponseDto> GetSupportPointsAsync(
        Guid actorId,
        string actorRole,
        Guid? targetUserId,
        CancellationToken cancellationToken = default)
    {
        var target = ResolveTarget(actorId, actorRole, targetUserId, allowMapModerator: false);
        var user = await repository.GetUserAsync(target, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{target}' was not found.");
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Support points are only available for Supporter accounts.");
        return new SupportPointResponseDto(
            user.AppUserId,
            user.FullName,
            user.SupporterPerformance?.CurrentSupportPoints ?? 0);
    }

    public async Task<SupporterPerformanceResponseDto> GetPerformanceAsync(
        Guid actorId,
        string actorRole,
        Guid? targetUserId,
        CancellationToken cancellationToken = default)
    {
        var target = ResolveTarget(actorId, actorRole, targetUserId, allowMapModerator: true);
        var user = await repository.GetUserAsync(target, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{target}' was not found.");
        var metrics = await repository.GetTaskMetricsAsync(target, cancellationToken);
        var completedDecisions = metrics.Completed + metrics.Cancelled + metrics.Declined;
        var successRate = completedDecisions == 0
            ? 0
            : Math.Round((decimal)metrics.Completed * 100 / completedDecisions, 2);
        var mayViewSupportPoints = IsRole(actorRole, "Supporter") ||
                                   IsRole(actorRole, "Dispatcher") ||
                                   IsRole(actorRole, "Administrator");
        return new SupporterPerformanceResponseDto(
            user.AppUserId,
            user.FullName,
            user.UserType,
            mayViewSupportPoints ? user.SupporterPerformance?.CurrentSupportPoints : null,
            metrics.Assigned,
            metrics.Completed,
            metrics.Cancelled,
            metrics.Declined,
            successRate,
            metrics.AverageResponseSeconds);
    }

    public async Task<SupportPointHistoryListDto> GetHistoryAsync(
        Guid actorId,
        string actorRole,
        Guid? targetUserId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var target = ResolveTarget(actorId, actorRole, targetUserId, allowMapModerator: false);
        var user = await repository.GetUserAsync(target, cancellationToken)
            ?? throw new KeyNotFoundException($"User with ID '{target}' was not found.");
        if (!string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Support point history is only available for Supporter accounts.");
        pageNumber = Math.Max(1, pageNumber);
        pageSize = pageSize is >= 1 and <= 100 ? pageSize : 10;
        var (items, total) = await repository.GetHistoryAsync(target, pageNumber, pageSize, cancellationToken);
        return new SupportPointHistoryListDto(
            target,
            items.Select(MapHistory).ToArray(),
            pageNumber,
            pageSize,
            total,
            (int)Math.Ceiling((double)total / pageSize));
    }

    public async Task<SupportPointHistoryItemDto> UpdatePointsAsync(
        Guid administratorId,
        string actorRole,
        UpdateSupportPointsRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!IsRole(actorRole, "Administrator"))
            throw new UnauthorizedAccessException("Only Administrators can update support points.");
        if (request.TargetUserId == Guid.Empty || request.PointDelta == 0)
            throw new ArgumentException("A target Supporter and a non-zero point change are required.");
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 5 or > 500)
            throw new ArgumentException("Reason must contain between 5 and 500 characters.");
        var key = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? Guid.NewGuid().ToString("N")
            : request.IdempotencyKey.Trim();
        var history = await repository.UpdatePointsAsync(
            request.TargetUserId,
            administratorId,
            request.PointDelta,
            reason,
            key,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);
        return MapHistory(history);
    }

    public async Task<SupportPointRestoreRequestResponseDto> CreateRestoreRequestAsync(
        Guid supporterId,
        string actorRole,
        CreateSupportPointRestoreRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (!IsRole(actorRole, "Supporter"))
            throw new UnauthorizedAccessException("Only Supporters can request restoration of support points.");
        var content = request.RequestContent?.Trim() ?? string.Empty;
        if (content.Length is < 10 or > 2000)
            throw new ArgumentException("Request content must contain between 10 and 2000 characters.");
        var history = await repository.GetHistoryByIdAsync(request.SupportPointHistoryId, cancellationToken)
            ?? throw new KeyNotFoundException("The support point history entry was not found.");
        if (history.SupporterUserId != supporterId)
            throw new UnauthorizedAccessException("You can only request restoration for your own support point history.");
        if (history.PointDelta >= 0)
            throw new InvalidOperationException("Only a support point deduction can be restored.");
        if (await repository.HasPendingRestoreRequestAsync(supporterId, history.SupportPointHistoryId, cancellationToken))
            throw new InvalidOperationException("A restore request for this deduction is already pending.");
        var created = await repository.AddRestoreRequestAsync(new PointRestoreRequest
        {
            RestoreRequestId = Guid.NewGuid(),
            RequesterUserId = supporterId,
            SupportPointHistoryId = history.SupportPointHistoryId,
            RequestContent = content,
            Status = "pending",
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime
        }, cancellationToken);
        return new SupportPointRestoreRequestResponseDto(
            created.RestoreRequestId,
            created.RequesterUserId,
            created.SupportPointHistoryId!.Value,
            created.RequestContent,
            created.Status,
            created.CreatedAt);
    }

    private static Guid ResolveTarget(Guid actorId, string role, Guid? requested, bool allowMapModerator)
    {
        var target = requested is { } id && id != Guid.Empty ? id : actorId;
        if (target == actorId) return target;
        var elevated = IsRole(role, "Administrator") || IsRole(role, "Dispatcher") ||
                       (allowMapModerator && IsRole(role, "MapModerator"));
        if (!elevated) throw new UnauthorizedAccessException("You cannot view another user's supporter performance.");
        return target;
    }

    private static bool IsRole(string actual, string expected) =>
        string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

    private static SupportPointHistoryItemDto MapHistory(SupportPointHistory history) => new(
        history.SupportPointHistoryId,
        history.PointDelta,
        history.BalanceAfter,
        history.EventType,
        history.Reason,
        history.CreatedAt,
        history.PointRestoreRequests.OrderByDescending(item => item.CreatedAt).FirstOrDefault()?.Status);
}
