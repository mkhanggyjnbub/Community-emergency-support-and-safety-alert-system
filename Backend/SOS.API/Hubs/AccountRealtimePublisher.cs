using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;

namespace SOS.API.Hubs;

public sealed class AccountRealtimePublisher(IHubContext<SafetyAlertHub> hub,
    ILogger<AccountRealtimePublisher> logger) : IAccountRealtimePublisher
{
    public async Task PublishRegistrationChangedAsync(Guid userId)
    {
        try { await hub.Clients.Groups(SafetyAlertHub.UserGroup(userId), SafetyAlertHub.SupporterDispatchersGroup).SendAsync("SupporterRegistrationChanged", new { }); }
        catch (Exception) { logger.LogWarning("Supporter registration was saved but realtime delivery failed."); }
    }

    public async Task PublishChangedAsync(string accountType)
    {
        try
        {
            await hub.Clients.Group(SafetyAlertHub.AccountManagersGroup)
                .SendAsync("AccountChanged", new { accountType });
        }
        catch (Exception)
        {
            // The database has committed; delivery failure must not fail the account operation.
            logger.LogWarning("Account changes were saved but realtime delivery failed.");
        }
    }
}
