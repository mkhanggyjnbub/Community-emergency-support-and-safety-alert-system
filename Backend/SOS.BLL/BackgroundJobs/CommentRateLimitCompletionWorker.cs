using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class CommentRateLimitCompletionWorker(
    CommentRateLimitCompletionQueue queue,
    ICommentRateLimitStore store,
    IOptions<RedisOptions> options,
    ILogger<CommentRateLimitCompletionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var pending in queue.ReadAllAsync(stoppingToken))
            await CompleteAsync(pending, stoppingToken);
    }

    private async Task CompleteAsync(
        PendingCommentRateLimitCompletion pending,
        CancellationToken cancellationToken)
    {
        var retryWindow = TimeSpan.FromSeconds(options.Value.CompletionRetryWindowSeconds);
        var attempt = 0;
        while (DateTimeOffset.UtcNow - pending.EnqueuedAt < retryWindow)
        {
            attempt++;
            var result = await store.CompleteAsync(pending.Reservation, cancellationToken);
            if (result.Outcome is CommentRateLimitCompletionOutcome.Completed
                or CommentRateLimitCompletionOutcome.AlreadyCompleted)
            {
                logger.LogInformation(
                    "Recovered deferred Redis comment completion after {AttemptCount} background attempt(s).",
                    attempt);
                return;
            }

            var delay = TimeSpan.FromMilliseconds(Math.Min(5000, 250 * Math.Pow(2, Math.Min(attempt - 1, 5))));
            var remaining = retryWindow - (DateTimeOffset.UtcNow - pending.EnqueuedAt);
            if (remaining <= TimeSpan.Zero) break;
            await Task.Delay(delay < remaining ? delay : remaining, cancellationToken);
        }

        logger.LogCritical(
            "Redis comment completion could not be confirmed within {RetryWindowSeconds} seconds. " +
            "PostgreSQL is already committed; durable reconciliation is required.",
            options.Value.CompletionRetryWindowSeconds);
    }
}
