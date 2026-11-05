using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.BackgroundJobs;

public sealed class SosDispatchWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<SosDispatchWorker> logger,
    TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2), timeProvider);
        do
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var requests = await scope.ServiceProvider
                    .GetRequiredService<ISosRequestRepository>()
                    .GetActiveAsync(stoppingToken);
                var dispatcher = scope.ServiceProvider.GetRequiredService<ISosDispatchService>();
                foreach (var request in requests)
                {
                    await dispatcher.DispatchAsync(
                        request,
                        ReadSetting(request.SettingsSnapshot, "notifyContacts", request.RequesterUser.NotifyContacts),
                        ReadSetting(request.SettingsSnapshot, "notifySafetyCircle", request.RequesterUser.NotifySafetyCircle),
                        stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogError(exception, "SOS audience expansion failed; the next cycle will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private static bool ReadSetting(string snapshot, string name, bool fallback)
    {
        try
        {
            using var document = JsonDocument.Parse(snapshot);
            return document.RootElement.TryGetProperty(name, out var value)
                ? value.ValueKind == JsonValueKind.True
                : fallback;
        }
        catch (JsonException) { return fallback; }
    }
}
