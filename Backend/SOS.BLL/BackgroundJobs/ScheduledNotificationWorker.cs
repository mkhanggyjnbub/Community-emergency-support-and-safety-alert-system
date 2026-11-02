using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.BLL.Services.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class ScheduledNotificationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledNotificationWorker> logger,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), timeProvider);
        do
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<INotificationService>();
                await service.ProcessDueScheduledNotificationsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Scheduled notification processing failed; the next run will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
