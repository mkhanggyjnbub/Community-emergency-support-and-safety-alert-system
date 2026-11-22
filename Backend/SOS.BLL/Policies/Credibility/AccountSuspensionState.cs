using SOS.DAL.Entities;

namespace SOS.BLL.Policies.Credibility;

public static class AccountSuspensionState
{
    public static bool IsSuspended(AppUser user, DateTime utcNow) =>
        user.SuspensionIsPermanent
        || user.SuspendedUntil is { } suspendedUntil && suspendedUntil > utcNow
        || string.Equals(user.Status, "suspended", StringComparison.OrdinalIgnoreCase)
            && user.SuspendedUntil is null;

    public static bool IsActive(AppUser user, DateTime utcNow) =>
        string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase)
        || string.Equals(user.Status, "suspended", StringComparison.OrdinalIgnoreCase)
            && !user.SuspensionIsPermanent
            && user.SuspendedUntil is { } suspendedUntil
            && suspendedUntil <= utcNow;
}
