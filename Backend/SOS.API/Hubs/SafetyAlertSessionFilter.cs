using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Hubs;

public sealed class SafetyAlertSessionFilter(IAuthService auth) : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext context,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var user = context.Context.User;
        var id = user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.FindFirstValue("sub");
        var loginType = user?.FindFirstValue(AuthConstants.LoginTypeClaim);
        if (!Guid.TryParse(id, out var userId) || loginType is null ||
            !Guid.TryParse(user?.FindFirstValue(AuthConstants.SessionIdClaim), out var sessionId) ||
            !await auth.IsAccessTokenActiveAsync(userId, loginType, sessionId, context.Context.ConnectionAborted))
        {
            context.Context.Abort();
            throw new HubException("The login session is no longer active.");
        }
        return await next(context);
    }
}
