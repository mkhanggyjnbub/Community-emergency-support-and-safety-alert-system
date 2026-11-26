using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Implementations;

internal static class PenaltyAppealSchedule
{
    internal static AccountSuspensionWindow? ToWindow(ViolationRecord item) =>
        item.AccountSuspensionFrom is { } start && (item.AppealSubmittedAt is null || item.AppealDecision == "rejected")
            ? new(start, item.AppliedPermanentSuspension ? null : start.AddMinutes(item.AppliedSuspensionMinutes))
            : null;

    internal static async Task RefreshAsync(SosDbContext db, AppUser user, DateTime now, CancellationToken ct, ViolationRecord? changed = null)
    {
        var decisions = await PenaltyAppealRepository.WithAppeals(db.ViolationRecords.AsNoTracking())
            .Where(item => item.UserId == user.AppUserId && item.CredibilityHistories.Any(row => row.IdempotencyKey.StartsWith(ViolationRecord.AppealAnchorPrefix)) &&
                (item.AppliedPermanentSuspension || item.AppliedSuspensionMinutes > 0))
            .ToDictionaryAsync(item => item.ViolationRecordId, ct);
        var previous = Windows(decisions.Values);
        if (changed is not null) decisions[changed.ViolationRecordId] = changed;

        var current = AccountSuspensionWindow.Read(user);
        var legacy = current is not null && !previous.Contains(current) ? current : null;
        var windows = Windows(decisions.Values);
        if (legacy is not null) windows.Add(legacy);
        var next = windows.Where(window => window.Until is null || window.Until > now)
            .OrderBy(window => window.From).FirstOrDefault();

        var latestStarted = windows.Where(window => window.From <= now).Max(window => (DateTime?)window.From);
        if (current != next && latestStarted is { } started && started != DateTime.UnixEpoch)
            await db.LoginDevices.Where(device => device.AppUserId == user.AppUserId &&
                device.RevokedAt == null && device.CreatedAt < started)
                .ExecuteUpdateAsync(update => update.SetProperty(device => device.RevokedAt, now), ct);

        if (user.Status == "suspended" && legacy?.Until is { } end && end <= now)
            user.Status = "active";
        user.SuspendedFrom = next?.From == DateTime.UnixEpoch ? null : next?.From;
        user.SuspendedUntil = next?.Until;
        user.SuspensionIsPermanent = next is { Until: null } && (next.From != DateTime.UnixEpoch || user.SuspensionIsPermanent);
    }

    internal static List<AccountSuspensionWindow> Windows(IEnumerable<ViolationRecord> decisions)
    {
        var windows = new List<AccountSuspensionWindow>();
        foreach (var next in decisions.Select(ToWindow).OfType<AccountSuspensionWindow>().OrderBy(window => window.From))
        {
            if (windows.Count == 0 || windows[^1].Until is { } end && end < next.From)
                windows.Add(next);
            else if (windows[^1].Until is { } currentEnd && (next.Until is null || next.Until > currentEnd))
                windows[^1] = windows[^1] with { Until = next.Until };
        }
        return windows;
    }
}
