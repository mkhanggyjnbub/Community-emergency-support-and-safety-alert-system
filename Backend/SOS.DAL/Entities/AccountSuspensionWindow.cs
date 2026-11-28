namespace SOS.DAL.Entities;

public sealed record AccountSuspensionWindow(DateTime From, DateTime? Until)
{
    public bool IsEffective(DateTime now) => From <= now && (Until is null || now < Until);

    public static AccountSuspensionWindow? Read(AppUser user) =>
        user.SuspensionIsPermanent || user.SuspendedUntil.HasValue ||
        (user.SuspendedFrom is null && user.Status == "suspended")
            ? new(user.SuspendedFrom ?? DateTime.UnixEpoch,
                user.SuspensionIsPermanent ? null : user.SuspendedUntil)
            : null;
}
