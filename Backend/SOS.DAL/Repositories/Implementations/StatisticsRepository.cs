using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class StatisticsRepository(SosDbContext db) : IStatisticsRepository
{
    // Classification is based on confirmed violations, not the number of reports.
    private IQueryable<ViolationRecord> FalseViolations() => db.ViolationRecords.AsNoTracking().Where(v =>
        v.Status == "valid" && v.Behavior.BehaviorCode == "CUSTOMER_FAKE_SOS" && v.SourceReport != null && v.SourceReport.SosRequestId != null);
    private IQueryable<SosRequest> FalseSos()
    {
        var ids = FalseViolations().Select(v => v.SourceReport!.SosRequestId);
        return db.SosRequests.AsNoTracking().Where(s => ids.Contains(s.SosRequestId));
    }

    public async Task<StatisticsData> GetAsync(string kind, DateTime startUtc, DateTime endUtc, DateTime previousStartUtc,
        int page, int pageSize, bool includeDetails, CancellationToken ct)
    {
        var values = new Dictionary<string, decimal?>();
        var distributions = new Dictionary<string, IReadOnlyList<StatisticsBucketData>>();
        IReadOnlyList<StatisticsRowData> rows = [];
        IReadOnlyList<StatisticsDayData> trend;
        int total, previous;
        var skip = checked((page - 1) * pageSize);
        if (kind is "sos" or "false-sos")
        {
            var source = kind == "sos" ? db.SosRequests.AsNoTracking() : FalseSos();
            var selected = source.Where(s => s.TriggeredAt >= startUtc && s.TriggeredAt < endUtc);
            total = await selected.CountAsync(ct);
            previous = await source.CountAsync(s => s.TriggeredAt >= previousStartUtc && s.TriggeredAt < startUtc, ct);
            trend = await selected.GroupBy(s => s.TriggeredAt.AddHours(7).Date)
                .Select(g => new StatisticsDayData(g.Key, g.Count())).ToListAsync(ct);
            if (kind == "sos")
            {
                var counts = await selected.GroupBy(s => s.Status).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
                values["open"] = counts.Where(x => x.Label is "active" or "pending").Sum(x => x.Count);
                values["resolved"] = counts.Where(x => x.Label == "resolved").Sum(x => x.Count);
                values["resolvedRate"] = total == 0 ? null : values["resolved"] * 100m / total;
                if (includeDetails)
                {
                    distributions["Status"] = counts;
                    distributions["Danger level"] = await selected.GroupBy(s => s.DangerLevel).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
                    distributions["Hour of day (UTC+7)"] = await selected.GroupBy(s => s.TriggeredAt.AddHours(7).Hour)
                        .OrderBy(g => g.Key).Select(g => new StatisticsBucketData(g.Key.ToString(), g.Count())).ToListAsync(ct);
                }
            }
            else
            {
                var allSos = await db.SosRequests.CountAsync(s => s.TriggeredAt >= startUtc && s.TriggeredAt < endUtc, ct);
                var violations = FalseViolations().Where(v => v.SourceReport!.SosRequest!.TriggeredAt >= startUtc && v.SourceReport.SosRequest.TriggeredAt < endUtc);
                var automaticIds = violations.Where(v => v.HandledByStaffId == null).Select(v => v.SourceReport!.SosRequestId).Distinct();
                var automatic = await automaticIds.CountAsync(ct);
                values["falseRate"] = allSos == 0 ? null : total * 100m / allSos;
                values["automatic"] = automatic;
                values["manual"] = total - automatic;
                values["deducted"] = await violations.SumAsync(v => (int?)v.AppliedCredibilityDeduction, ct) ?? 0;
                if (includeDetails) distributions["Decision source"] = [new("Automatic", automatic), new("Staff", total - automatic)];
            }
            if (includeDetails) rows = await selected.OrderByDescending(s => s.TriggeredAt).ThenBy(s => s.SosRequestId).Skip(skip).Take(pageSize)
                .Select(s => new StatisticsRowData(s.SosRequestId, s.RequesterUser.FullName, s.DangerLevel, s.Status, s.TriggeredAt, null, null)).ToListAsync(ct);
        }
        else if (kind == "users")
        {
            var users = db.AppUsers.AsNoTracking();
            var selected = users.Where(u => u.CreatedAt >= startUtc && u.CreatedAt < endUtc);
            total = await selected.CountAsync(ct);
            previous = await users.CountAsync(u => u.CreatedAt >= previousStartUtc && u.CreatedAt < startUtc, ct);
            trend = await selected.GroupBy(u => u.CreatedAt.AddHours(7).Date).Select(g => new StatisticsDayData(g.Key, g.Count())).ToListAsync(ct);
            var snapshot = await users.GroupBy(u => 1).Select(g => new {
                Total = g.Count(), Active = g.Count(u => u.Status == "active"), Supporters = g.Count(u => u.UserType == "Supporter"),
                Verified = g.Count(u => u.EkycVerifications.Any(v => v.Status == "approved")), AverageScore = g.Average(u => (double?)u.CredibilityScore)
            }).SingleOrDefaultAsync(ct);
            values["accounts"] = snapshot?.Total ?? 0; values["active"] = snapshot?.Active ?? 0;
            values["supporters"] = snapshot?.Supporters ?? 0; values["verified"] = snapshot?.Verified ?? 0;
            values["averageScore"] = snapshot?.AverageScore is double average ? (decimal)average : null;
            if (includeDetails)
            {
                distributions["Current roles"] = await users.GroupBy(u => u.UserType).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
                distributions["Current account status"] = await users.GroupBy(u => u.Status).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
                distributions["Current credibility"] = await users.GroupBy(u => u.CredibilityScore >= 80 ? "80 and above" : u.CredibilityScore >= 50 ? "50–79" : "Below 50")
                    .Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
                rows = await selected.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.AppUserId).Skip(skip).Take(pageSize)
                    .Select(u => new StatisticsRowData(u.AppUserId, u.FullName, u.UserType, u.Status, u.CreatedAt, u.CredibilityScore, null)).ToListAsync(ct);
            }
        }
        else if (kind == "rescue")
        {
            var source = db.RescueRequests.AsNoTracking();
            var selected = source.Where(r => r.AssignedAt >= startUtc && r.AssignedAt < endUtc);
            total = await selected.CountAsync(ct);
            previous = await source.CountAsync(r => r.AssignedAt >= previousStartUtc && r.AssignedAt < startUtc, ct);
            trend = await selected.GroupBy(r => r.AssignedAt.AddHours(7).Date).Select(g => new StatisticsDayData(g.Key, g.Count())).ToListAsync(ct);
            var counts = await selected.GroupBy(r => r.Status).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
            var completed = counts.Where(c => c.Label == "completed").Sum(c => c.Count);
            values["completed"] = completed; values["cancelled"] = counts.Where(c => c.Label == "cancelled").Sum(c => c.Count);
            values["completionRate"] = total == 0 ? null : completed * 100m / total;
            // Declines and pending invitations are not successful response samples.
            var responses = selected.Where(r => r.RespondedAt >= r.AssignedAt && (r.Status == "accepted" || r.Status == "en_route" || r.Status == "arrived" || r.Status == "completed"));
            values["responseSamples"] = await responses.CountAsync(ct);
            var seconds = await responses.Select(r => (double?)(r.RespondedAt!.Value - r.AssignedAt).TotalSeconds).AverageAsync(ct);
            values["responseSeconds"] = seconds.HasValue ? (decimal)seconds.Value : null;
            if (includeDetails)
            {
                distributions["Assignment status"] = counts;
                distributions["Top supporters · completed assignments"] = await selected.Where(r => r.Status == "completed")
                    .GroupBy(r => new { r.SupporterUserId, r.SupporterUser.FullName }).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.SupporterUserId)
                    .Take(8).Select(g => new StatisticsBucketData(g.Key.FullName, g.Count())).ToListAsync(ct);
                rows = await selected.OrderByDescending(r => r.AssignedAt).ThenBy(r => r.RescueRequestId).Skip(skip).Take(pageSize)
                    .Select(r => new StatisticsRowData(r.RescueRequestId, r.SupporterUser.FullName, r.SosRequest.DangerLevel, r.Status, r.AssignedAt, null,
                        r.RespondedAt >= r.AssignedAt && r.Status != "declined" && r.Status != "cancelled" && r.Status != "pending" ? (double?)(r.RespondedAt!.Value - r.AssignedAt).TotalSeconds : null)).ToListAsync(ct);
            }
        }
        else throw new ArgumentException("Unsupported statistics type.");
        values["total"] = total;
        return new(total, previous, trend, values, distributions, rows, total);
    }
}
