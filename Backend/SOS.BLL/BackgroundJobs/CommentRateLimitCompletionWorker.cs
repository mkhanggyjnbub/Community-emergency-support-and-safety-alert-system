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
    private const int ConsumerCount = 4;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var consumers = Enumerable.Range(0, ConsumerCount)
            .Select(_ => ConsumeAsync(stoppingToken));
        await Task.WhenAll(consumers);
    }

    private async Task ConsumeAsync(CancellationToken cancellationToken)
    {
        await foreach (var pending in queue.ReadAllAsync(cancellationToken))
            await CompleteAsync(pending, cancellationToken);
    }

    private async Task CompleteAsync(
        PendingCommentRateLimitCompletion pending,
        CancellationToken cancellationToken)
    {
        var retryWindow = TimeSpan.FromSeconds(options.Value.CompletionRetryWindowSeconds);
        var startedAt = DateTimeOffset.UtcNow;
        var attempt = 0;
        while (DateTimeOffset.UtcNow - startedAt < retryWindow)
        {
            attempt++;
            CommentRateLimitCompletionResult result;
            try
            {
                result = await store.CompleteAsync(pending.Reservation, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    "Deferred Redis comment completion threw an unexpected exception. " +
                    "ExceptionType={ExceptionType}, Attempt={AttemptCount}.",
                    exception.GetType().Name, attempt);
                result = new(CommentRateLimitCompletionOutcome.TemporarilyUnavailable);
            }
            if (result.Outcome is CommentRateLimitCompletionOutcome.Completed
                or CommentRateLimitCompletionOutcome.AlreadyCompleted)
            {
                logger.LogInformation(
                    "Recovered deferred Redis comment completion after {AttemptCount} background attempt(s). " +
                    "QueueDelayMilliseconds={QueueDelayMilliseconds}.",
                    attempt, Math.Max(0, (long)(startedAt - pending.EnqueuedAt).TotalMilliseconds));
                return;
            }

            var delay = TimeSpan.FromMilliseconds(Math.Min(5000, 250 * Math.Pow(2, Math.Min(attempt - 1, 5))));
            var remaining = retryWindow - (DateTimeOffset.UtcNow - startedAt);
            if (remaining <= TimeSpan.Zero) break;
            await Task.Delay(delay < remaining ? delay : remaining, cancellationToken);
        }

        logger.LogCritical(
            "Redis comment completion could not be confirmed within {RetryWindowSeconds} seconds. " +
            "PostgreSQL is already committed; durable reconciliation is required.",
            options.Value.CompletionRetryWindowSeconds);
    }
}
