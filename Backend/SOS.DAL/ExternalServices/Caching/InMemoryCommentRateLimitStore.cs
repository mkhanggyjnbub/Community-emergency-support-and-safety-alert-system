using System.Globalization;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Caching;

// Process-local fallback. A single lock makes reservation and completion atomic within this API instance.
public sealed class InMemoryCommentRateLimitStore(TimeProvider clock) : ICommentRateLimitStore
{
    private const int LeaseSeconds = 30;
    private const string Prefix = "memory:comment:";
    private readonly Dictionary<Guid, UserState> _users = new();
    private readonly object _gate = new();

    public Task<CommentRateLimitResult> TryReserveAsync(CommentRateLimitRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            Prune(now);
            if (!_users.TryGetValue(request.UserId, out var state))
                _users[request.UserId] = state = new UserState();
            state.MaxWindowSeconds = Math.Max(state.MaxWindowSeconds,
                Math.Max(request.DailyWindowSeconds, Math.Max(request.ShortTermWindowSeconds, request.PerTargetWindowSeconds)));
            if (state.BlockedUntil > now)
                return Task.FromResult(Limited(state.BlockedUntil - now));
            if (state.PendingUntil > now)
                return Task.FromResult(Limited(TimeSpan.FromSeconds(1)));

            var window = TimeSpan.FromSeconds(request.ShortTermWindowSeconds);
            var targetKey = TargetKey(request.TargetType, request.TargetId);
            state.Successes.RemoveAll(item => item.At <= now.AddSeconds(-state.MaxWindowSeconds));
            var retry = state.Successes.Count == 0 ? TimeSpan.Zero :
                state.Successes[^1].At.AddSeconds(request.CooldownSeconds) - now;
            var shortSuccesses = state.Successes.Where(item => item.At > now - window).ToList();
            if (shortSuccesses.Count >= request.ShortTermLimit)
                retry = Max(retry, shortSuccesses[0].At + window - now);
            var dailyWindow = TimeSpan.FromSeconds(request.DailyWindowSeconds);
            var dailySuccesses = state.Successes.Where(item => item.At > now - dailyWindow).ToList();
            if (dailySuccesses.Count >= request.DailyLimit)
                retry = Max(retry, dailySuccesses[0].At + dailyWindow - now);
            var targetWindow = TimeSpan.FromSeconds(request.PerTargetWindowSeconds);
            var targetSuccesses = state.Successes.Where(item => item.TargetKey == targetKey && item.At > now - targetWindow).ToList();
            var targetRetry = targetSuccesses.Count >= request.PerTargetLimit
                ? targetSuccesses[0].At + targetWindow - now : TimeSpan.Zero;
            if (retry > TimeSpan.Zero)
            {
                state.BlockedUntil = now + Min(retry, TimeSpan.FromSeconds(request.MaxRetryAfterSeconds));
                return Task.FromResult(Limited(state.BlockedUntil - now));
            }
            if (targetRetry > TimeSpan.Zero)
                return Task.FromResult(Limited(Min(targetRetry, TimeSpan.FromSeconds(request.MaxRetryAfterSeconds))));

            var duplicateKey = DuplicateKey(request.UserId, request.TargetType, request.TargetId, request.ContentHash);
            if (state.Duplicates.TryGetValue(duplicateKey, out var duplicate) && duplicate.Until > now)
                return Task.FromResult(new CommentRateLimitResult(CommentRateLimitOutcome.Duplicate));

            var id = Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture);
            state.PendingId = id;
            state.PendingUntil = now.AddSeconds(LeaseSeconds);
            return Task.FromResult(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted,
                Reservation: new CommentRateLimitReservation($"{Prefix}{request.UserId:N}",
                    $"{Prefix}{request.UserId:N}:pending", duplicateKey, id,
                    request.ShortTermWindowSeconds, request.DuplicateWindowSeconds,
                    $"{Prefix}{request.UserId:N}:daily", targetKey,
                    request.DailyWindowSeconds, request.PerTargetWindowSeconds)));
        }
    }

    public Task<CommentRateLimitRenewalResult> RenewAsync(CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var valid = TryState(reservation, out var state) && state is not null &&
                state.PendingId == reservation.ReservationId && state.PendingUntil > now;
            if (valid && state is not null) state.PendingUntil = now.AddSeconds(LeaseSeconds);
            return Task.FromResult(new CommentRateLimitRenewalResult(valid
                ? CommentRateLimitRenewalOutcome.Renewed : CommentRateLimitRenewalOutcome.LeaseLost));
        }
    }

    public Task<CommentRateLimitCompletionResult> CompleteAsync(CommentRateLimitReservation reservation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!TryState(reservation, out var state))
                return Task.FromResult(new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.TemporarilyUnavailable));
            var now = clock.GetUtcNow();
            if (state!.Successes.Any(item => item.Id == reservation.ReservationId))
                return Task.FromResult(new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.AlreadyCompleted));
            if (state!.Duplicates.TryGetValue(reservation.DuplicateKey, out var duplicate) &&
                duplicate.Id == reservation.ReservationId)
                return Task.FromResult(new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.AlreadyCompleted));
            state.Successes.RemoveAll(item => item.At <= now.AddSeconds(-state.MaxWindowSeconds));
            state.Successes.Add((reservation.ReservationId, now, reservation.TargetKey));
            state.Duplicates[reservation.DuplicateKey] =
                (reservation.ReservationId, now.AddSeconds(reservation.DuplicateWindowSeconds));
            if (state.PendingId == reservation.ReservationId)
            {
                state.PendingId = null;
                state.PendingUntil = default;
            }
            else
            {
                // A late completion must invalidate a newer lease granted against stale quota.
                state.PendingId = null;
                state.PendingUntil = default;
            }
            return Task.FromResult(new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.Completed));
        }
    }

    public Task ReleaseAsync(CommentRateLimitReservation reservation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (TryState(reservation, out var state) && state!.PendingId == reservation.ReservationId)
            {
                state.PendingId = null;
                state.PendingUntil = default;
            }
        }
        return Task.CompletedTask;
    }

    public Task<bool> RemoveDuplicateAsync(Guid userId, string targetType, Guid targetId,
        string contentHash, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_users.TryGetValue(userId, out var state))
                state.Duplicates.Remove(DuplicateKey(userId, targetType, targetId, contentHash));
        }
        return Task.FromResult(true);
    }

    private bool TryState(CommentRateLimitReservation reservation, out UserState? state)
    {
        state = null;
        return reservation.UserKey.StartsWith(Prefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(reservation.UserKey.AsSpan(Prefix.Length), "N", out var userId) &&
            _users.TryGetValue(userId, out state);
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var pair in _users.ToArray())
        {
            var state = pair.Value;
            state.Duplicates.Where(item => item.Value.Until <= now).Select(item => item.Key)
                .ToList().ForEach(key => state.Duplicates.Remove(key));
            state.Successes.RemoveAll(item => item.At <= now.AddSeconds(-state.MaxWindowSeconds));
            if (state.PendingUntil <= now) state.PendingId = null;
            if (state.PendingId is null && state.Successes.Count == 0 && state.Duplicates.Count == 0)
                _users.Remove(pair.Key);
        }
    }

    private static string DuplicateKey(Guid userId, string targetType, Guid targetId, string hash) =>
        $"{Prefix}{userId:N}:duplicate:{targetType}:{targetId:N}:{hash}";
    private static string TargetKey(string targetType, Guid targetId) => $"{targetType}:{targetId:N}";
    private static CommentRateLimitResult Limited(TimeSpan remaining) =>
        new(CommentRateLimitOutcome.RateLimited, Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds)));
    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;

    private sealed class UserState
    {
        public List<(string Id, DateTimeOffset At, string TargetKey)> Successes { get; } = [];
        public int MaxWindowSeconds { get; set; } = 86400;
        public Dictionary<string, (string Id, DateTimeOffset Until)> Duplicates { get; } = [];
        public string? PendingId { get; set; }
        public DateTimeOffset PendingUntil { get; set; }
        public DateTimeOffset BlockedUntil { get; set; }
    }
}
