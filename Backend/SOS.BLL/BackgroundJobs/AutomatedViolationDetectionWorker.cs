using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.BLL.Services.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class AutomatedViolationDetectionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<AutomatedViolationDetectionWorker> logger,
    TimeProvider timeProvider) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(ScanInterval, timeProvider);
        do
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider
                    .GetRequiredService<IAutomatedViolationDetectionService>();
                await service.ScanOverdueBehaviorAsync(
                    timeProvider.GetUtcNow().UtcDateTime,
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Automatic violation scan failed; the next run will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
