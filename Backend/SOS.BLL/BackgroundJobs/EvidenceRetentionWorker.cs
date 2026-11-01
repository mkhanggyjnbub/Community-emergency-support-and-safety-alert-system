using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class EvidenceRetentionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<EvidenceRetentionWorker> logger,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), timeProvider);
        do
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IEvidenceRepository>();
                await repository.PurgeExpiredAsync(
                    timeProvider.GetUtcNow().UtcDateTime.AddDays(-30), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Evidence retention cleanup failed; the next run will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
