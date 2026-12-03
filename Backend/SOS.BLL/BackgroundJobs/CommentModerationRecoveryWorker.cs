using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class CommentModerationRecoveryWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<CommentModerationRecoveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var retryDelay = TimeSpan.FromSeconds(30);
            try
            {
                using var scope = scopes.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<ICommentRepository>();
                var moderation = scope.ServiceProvider.GetRequiredService<ICommentModerationClient>();
                var publisher = scope.ServiceProvider.GetService<ICommentRealtimePublisher>();
                var pending = await repository.GetPendingModerationAsync(20, stoppingToken);
                foreach (var item in pending)
                {
                    var target = await repository.FindTargetAsync(item.TargetType, item.TargetId, stoppingToken);
                    var analysis = await moderation.AnalyzeAsync(new CommentModerationRequest(
                        item.Content, item.TargetType, target?.Name, target?.Description), stoppingToken);
                    if (!await repository.CompletePendingModerationAsync(item.AnalysisId, analysis, stoppingToken))
                        continue;
                    if (analysis.Decision.Action == "HIDE" && publisher is not null)
                    {
                        try
                        {
                            await publisher.PublishDeletedAsync(new CommentDeletedRealtimeEvent(
                                Guid.CreateVersion7(), item.TargetType, item.TargetId, item.CommentId,
                                clock.GetUtcNow().UtcDateTime), stoppingToken);
                        }
                        catch (Exception exception) when (exception is not OperationCanceledException)
                        {
                            logger.LogWarning(exception, "Could not publish hidden comment {CommentId}.", item.CommentId);
                        }
                    }
                }
                if (pending.Count == 20) retryDelay = TimeSpan.FromSeconds(1);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Deferred comment moderation failed; retrying later.");
            }
            await Task.Delay(retryDelay, clock, stoppingToken);
        }
    }
}
