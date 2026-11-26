using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class AccountSuspensionWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<AccountSuspensionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IPenaltyAppealRepository>()
                    .AdvanceWindowsAsync(clock.GetUtcNow().UtcDateTime, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not advance account suspension windows.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
