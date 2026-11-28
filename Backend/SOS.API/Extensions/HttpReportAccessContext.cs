using System.Security.Claims;
using SOS.DAL.Repositories.Interfaces;
using SOS.Shared.Constants;

namespace SOS.API.Extensions;

public sealed class HttpReportAccessContext(IHttpContextAccessor accessor) : IReportAccessContext
{
    public string? StaffRole => accessor.HttpContext?.User.FindFirstValue(AuthConstants.LoginTypeClaim) == AuthConstants.StaffLoginType
        ? accessor.HttpContext.User.FindFirstValue(ClaimTypes.Role) : null;
}
