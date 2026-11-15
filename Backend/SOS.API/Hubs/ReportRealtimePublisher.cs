using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class ReportRealtimePublisher(IHubContext<SafetyAlertHub> hub,
    ILogger<ReportRealtimePublisher> logger) : IReportRealtimePublisher
{
    public async Task PublishChangedAsync()
    {
        try
        {
            await hub.Clients.Group(SafetyAlertHub.AccountManagersGroup)
                .SendAsync("ReportChanged", new { });
        }
        catch (Exception)
        {
            // The database has committed; delivery failure must not fail the report operation.
            logger.LogWarning("Report changes were saved but realtime delivery failed.");
        }
    }
}
