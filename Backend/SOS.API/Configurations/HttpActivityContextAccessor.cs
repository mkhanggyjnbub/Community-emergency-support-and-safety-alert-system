using System.Security.Claims;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.Shared.Constants;
namespace SOS.API.Configurations;
public sealed class HttpActivityContextAccessor(IHttpContextAccessor accessor) : IActivityContextAccessor
{
    private const string CorrelationKey = "sos:activity-request-id";
    public ActivityContext Current {
        get {
            var http = accessor.HttpContext;
            if (http == null) return new();
            if (!http.Items.TryGetValue(CorrelationKey,out var correlation)) http.Items[CorrelationKey] = correlation = Guid.CreateVersion7();
            Guid? user = null, staff = null;
            if (http.User.Identity?.IsAuthenticated == true && Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? http.User.FindFirstValue("sub"), out var id) && id != Guid.Empty) {
                if (http.User.FindFirstValue(AuthConstants.LoginTypeClaim) == AuthConstants.UserLoginType) user = id;
                else if (http.User.FindFirstValue(AuthConstants.LoginTypeClaim) == AuthConstants.StaffLoginType) staff = id;
            }
            return new(user,staff,(Guid)correlation!);
        }
    }
}
