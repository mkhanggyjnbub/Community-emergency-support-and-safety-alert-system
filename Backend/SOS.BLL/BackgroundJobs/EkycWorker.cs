using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Ekyc;
namespace SOS.BLL.BackgroundJobs;
public sealed record EkycJob(Guid UserId, Guid VerificationId, EkycImages Images);
public sealed class EkycJobQueue
{
    private readonly Channel<EkycJob> channel = Channel.CreateBounded<EkycJob>(new BoundedChannelOptions(1) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    public bool TryEnqueue(EkycJob job) => channel.Writer.TryWrite(job);
    public IAsyncEnumerable<EkycJob> ReadAsync(CancellationToken ct) => channel.Reader.ReadAllAsync(ct);
    public void Clear() { while (channel.Reader.TryRead(out var job)) job.Images.Dispose(); }
}
public sealed class EkycWorker(EkycJobQueue queue, IServiceScopeFactory scopes, ILogger<EkycWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        try {
            await foreach (var job in queue.ReadAsync(stoppingToken)) {
                using (job.Images) using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken)) {
                    timeout.CancelAfter(TimeSpan.FromMinutes(3));
                    try { using var scope = scopes.CreateScope(); await scope.ServiceProvider.GetRequiredService<IEkycService>().ProcessAsync(job.UserId, job.VerificationId, job.Images, timeout.Token); }
                    catch (Exception) { logger.LogWarning("An eKYC worker could not persist its result. The session lease will expire."); }
                }
            }
        } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { queue.Clear(); }
    }
}
