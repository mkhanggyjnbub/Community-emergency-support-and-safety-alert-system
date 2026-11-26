using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Implementations;

internal static class SupporterPointSuspension
{
    internal const int MinimumBalance = 30;
    internal const int DurationDays = ViolationRecord.SupporterSuspensionDays;

    internal static void ApplyAfterDeduction(AppUser user, int balance, DateTime now)
    {
        if (balance >= MinimumBalance || user.UserType != "Supporter" || user.SupporterStatus != "active")
            return;

        user.SupporterStatus = "suspended";
        user.SupporterSuspendedUntil = now.AddDays(DurationDays);
        user.IsAvailableForSupport = false;
        user.UpdatedAt = now;
    }
}
