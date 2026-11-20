using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class MapStatisticsRepository(SosDbContext db) : IMapStatisticsRepository
{
    private sealed class MapRecord
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = "";
        public string Status { get; init; } = "";
        public string Risk { get; init; } = "";
        public string Category { get; init; } = "";
        public DateTime CreatedAt { get; init; }
        public bool Active { get; init; }
    }

    public async Task<StatisticsData> GetAsync(string kind, DateTime start, DateTime end, DateTime previousStart,
        DateTime weekStart, DateTime now, int page, int pageSize, bool details, CancellationToken ct)
    {
        // Project scalar fields only; no geometry, creator joins or zone/checkpoint relation counts.
        var source = kind switch
        {
            "checkpoints" => db.Checkpoints.AsNoTracking().Select(x => new MapRecord {
                Id = x.CheckpointId, Name = x.CheckpointName, Status = x.Status, Risk = x.RiskLevel,
                Category = x.Visibility, CreatedAt = x.CreatedAt,
                Active = x.Status == "approved" && x.Visibility == "public" && x.ExpiresAt != null && x.ExpiresAt > now }),
            "dangerous-routes" => db.DangerousRoutes.AsNoTracking().Select(x => new MapRecord {
                Id = x.RouteId, Name = x.RouteName, Status = x.Status, Risk = x.RiskLevel,
                Category = x.Visibility, CreatedAt = x.CreatedAt,
                Active = x.Status == "approved" && x.Visibility == "public" && x.ExpiresAt != null && x.ExpiresAt > now }),
            "danger-zones" => db.DangerZones.AsNoTracking().Select(x => new MapRecord {
                Id = x.ZoneId, Name = x.ZoneName, Status = x.Status, Risk = x.RiskLevel,
                Category = x.CreatedType, CreatedAt = x.CreatedAt,
                Active = x.Status == "approved" && x.ExpiresAt != null && x.ExpiresAt > now }),
            _ => throw new KeyNotFoundException("Map statistics type not found.")
        };
        var selected = source.Where(x => x.CreatedAt >= start && x.CreatedAt < end);
        var total = await selected.CountAsync(ct);
        var previous = await source.CountAsync(x => x.CreatedAt >= previousStart && x.CreatedAt < start, ct);
        var snapshot = await source.GroupBy(x => 1).Select(g => new {
            Total = g.Count(), Active = g.Count(x => x.Active), Pending = g.Count(x => x.Status == "pending"),
            Approved = g.Count(x => x.Status == "approved"), Rejected = g.Count(x => x.Status == "rejected"),
            Archived = g.Count(x => x.Status == "archived")
        }).SingleOrDefaultAsync(ct);
        var weekly = await source.CountAsync(x => x.CreatedAt >= weekStart && x.CreatedAt < now, ct);
        var previousWeekEnd = now.AddDays(-7);
        var previousWeekStart = weekStart.AddDays(-7);
        var previousWeekly = await source.CountAsync(x => x.CreatedAt >= previousWeekStart && x.CreatedAt < previousWeekEnd, ct);
        var values = new Dictionary<string, decimal?> {
            ["records"] = snapshot?.Total ?? 0, ["total"] = total, ["previous"] = previous,
            ["pending"] = snapshot?.Pending ?? 0, ["approved"] = snapshot?.Approved ?? 0,
            ["rejected"] = snapshot?.Rejected ?? 0, ["archived"] = snapshot?.Archived ?? 0,
            ["active"] = snapshot?.Active ?? 0, ["weekly"] = weekly, ["previousWeekly"] = previousWeekly,
            ["weeklyDifference"] = weekly - previousWeekly,
            ["weeklyGrowth"] = previousWeekly == 0 ? null : Math.Round((weekly - previousWeekly) * 100m / previousWeekly, 1)
        };
        var trend = await selected.GroupBy(x => x.CreatedAt.AddHours(7).Date)
            .OrderBy(g => g.Key).Select(g => new StatisticsDayData(g.Key, g.Count())).ToListAsync(ct);
        var distributions = new Dictionary<string, IReadOnlyList<StatisticsBucketData>>();
        IReadOnlyList<StatisticsRowData> rows = [];
        if (details)
        {
            distributions["Status (selected creation cohort)"] = await selected.GroupBy(x => x.Status)
                .OrderBy(g => g.Key).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
            distributions["Risk level"] = await selected.GroupBy(x => x.Risk)
                .OrderBy(g => g.Key).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
            distributions[kind == "danger-zones" ? "Created type" : "Visibility"] = await selected.GroupBy(x => x.Category)
                .OrderBy(g => g.Key).Select(g => new StatisticsBucketData(g.Key, g.Count())).ToListAsync(ct);
            rows = await selected.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                .Skip(checked((page - 1) * pageSize)).Take(pageSize)
                .Select(x => new StatisticsRowData(x.Id, x.Name, x.Risk, x.Status, x.CreatedAt, null, null)).ToListAsync(ct);
        }
        return new(total, previous, trend, values, distributions, rows, total);
    }
}
