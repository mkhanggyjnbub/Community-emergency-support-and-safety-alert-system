using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Hubs;

[Authorize]
public sealed class SafetyAlertHub : Hub
{
    private readonly ICommentService _commentService;
    private readonly ISupporterPresenceService _supporterPresence;

    public SafetyAlertHub(
        ICommentService commentService,
        ISupporterPresenceService supporterPresence)
    {
        _commentService = commentService;
        _supporterPresence = supporterPresence;
    }

    public const string AccountManagersGroup = "accounts:managers";
    public const string SupporterDispatchersGroup = "supporters:dispatchers";
    public static bool CanViewAccounts(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true
        && user.FindFirstValue(AuthConstants.LoginTypeClaim) == AuthConstants.StaffLoginType
        && (user.IsInRole("Administrator") || user.IsInRole("Dispatcher") || user.IsInRole("MapModerator"));

    public const string MapViewersGroup = "map:viewers";
    public const string MapManagersGroup = "map:managers";
    public const string CheckpointViewersGroup = MapViewersGroup;
    public const string CheckpointManagersGroup = MapManagersGroup;
    public const string AdministratorsGroup = "staff:administrators";
    public const string AccountViewersGroup = "staff:account-viewers";
    public const string CredibilityCatalogViewersGroup = "credibility:catalog:viewers";

    public static string UserGroup(Guid userId) => $"user:{userId:D}";

    public static string StaffGroup(Guid staffId) => $"staff:{staffId:D}";

    public async Task JoinCommentGroup(string targetType, Guid targetId)
    {
        try
        {
            var normalizedTargetType = await _commentService.RequireRealtimeAccessAsync(
                targetType,
                targetId,
                Context.User?.FindFirstValue(ClaimTypes.Role) ?? string.Empty,
                Context.ConnectionAborted);
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                CommentRealtimeGroups.For(normalizedTargetType, targetId),
                Context.ConnectionAborted);
        }
        catch (Exception exception) when (
            exception is ArgumentException or KeyNotFoundException or UnauthorizedAccessException)
        {
            throw new HubException("The comment target is unavailable for this account.");
        }
    }

    public Task LeaveCommentGroup(string targetType, Guid targetId)
    {
        if (targetId == Guid.Empty)
            throw new HubException("A valid comment target is required.");
        try
        {
            return Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                CommentRealtimeGroups.For(CommentRealtimeGroups.Normalize(targetType), targetId),
                Context.ConnectionAborted);
        }
        catch (ArgumentException)
        {
            throw new HubException("A valid comment target is required.");
        }
    }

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
        if (IsSupporterUser())
        {
            await _supporterPresence.ConnectedAsync(
                actorId,
                Context.ConnectionId,
                Context.ConnectionAborted);
        }
        if (Context.User?.IsInRole("MapModerator") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, MapManagersGroup);
        }
        if (Context.User?.IsInRole("Administrator") == true ||
            Context.User?.IsInRole("Admin") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdministratorsGroup);
        }
        if (Context.User?.IsInRole("Administrator") == true ||
            Context.User?.IsInRole("Admin") == true ||
            Context.User?.IsInRole("Dispatcher") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AccountViewersGroup);
        }
        if (Context.User?.IsInRole("Customer") == true ||
            Context.User?.IsInRole("Supporter") == true ||
            Context.User?.IsInRole("Administrator") == true ||
            Context.User?.IsInRole("Admin") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, CredibilityCatalogViewersGroup);
        }
        if (CanViewAccounts(Context.User))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AccountManagersGroup);
        }
        if (loginType == AuthConstants.StaffLoginType && Context.User?.IsInRole("Dispatcher") == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, SupporterDispatchersGroup);
        await base.OnConnectedAsync();
    }

    public async Task SupporterHeartbeat()
    {
        var supporterId = RequireSupporterId();
        await _supporterPresence.HeartbeatAsync(
            supporterId,
            Context.ConnectionId,
            Context.ConnectionAborted);
    }

    public async Task SupporterInactive()
    {
        _ = RequireSupporterId();
        await _supporterPresence.DisconnectedAsync(
            Context.ConnectionId,
            Context.ConnectionAborted);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (IsSupporterUser())
        {
            await _supporterPresence.DisconnectedAsync(
                Context.ConnectionId,
                CancellationToken.None);
        }
        await base.OnDisconnectedAsync(exception);
    }

    private bool IsSupporterUser() =>
        Context.User?.FindFirstValue(AuthConstants.LoginTypeClaim) == AuthConstants.UserLoginType &&
        Context.User?.IsInRole("Supporter") == true;

    private Guid RequireSupporterId()
    {
        var claim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? Context.User?.FindFirstValue("sub");
        if (!IsSupporterUser() || !Guid.TryParse(claim, out var supporterId) || supporterId == Guid.Empty)
            throw new HubException("Only an authenticated Supporter can update presence.");
        return supporterId;
    }
}
