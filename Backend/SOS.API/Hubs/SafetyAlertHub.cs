using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SOS.Shared.Constants;

namespace SOS.API.Hubs;

[Authorize]
public sealed class SafetyAlertHub : Hub
{
    public const string MapViewersGroup = "map:viewers";
    public const string MapManagersGroup = "map:managers";
    public const string CheckpointViewersGroup = MapViewersGroup;
    public const string CheckpointManagersGroup = MapManagersGroup;

    public static string UserGroup(Guid userId) => $"user:{userId:D}";

    public static string StaffGroup(Guid staffId) => $"staff:{staffId:D}";

    public override async Task OnConnectedAsync()
    {
        var claimValue = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? Context.User?.FindFirstValue("sub");
        var loginType = Context.User?.FindFirstValue(AuthConstants.LoginTypeClaim);
        if (!Guid.TryParse(claimValue, out var actorId) || actorId == Guid.Empty ||
            loginType is not (AuthConstants.UserLoginType or AuthConstants.StaffLoginType))
        {
            Context.Abort();
            return;
        }

        var group = loginType == AuthConstants.UserLoginType
            ? UserGroup(actorId)
            : StaffGroup(actorId);
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        await Groups.AddToGroupAsync(Context.ConnectionId, MapViewersGroup);
        if (Context.User?.IsInRole("MapModerator") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, MapManagersGroup);
        }
        await base.OnConnectedAsync();
    }
}
