using SOS.DAL.Entities;

namespace SOS.BLL.Policies.Credibility;

public static class AccountSuspensionState
{
    public static bool IsSuspended(AppUser user, DateTime utcNow) => AccountSuspensionWindow.Read(user)?.IsEffective(utcNow) == true;

    public static bool IsActive(AppUser user, DateTime utcNow) => !IsSuspended(user, utcNow) &&
        (string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(user.Status, "suspended", StringComparison.OrdinalIgnoreCase) &&
         user.SuspendedUntil is { } end && end <= utcNow);

    public static bool InvalidatesSession(AppUser user, DateTime createdAt, DateTime now) =>
        AccountSuspensionWindow.Read(user) is { } window && window.From <= now && createdAt < window.From;
}
