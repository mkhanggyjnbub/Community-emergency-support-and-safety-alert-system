using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class MapStatisticsService(IMapStatisticsRepository repository, TimeProvider clock) : IMapStatisticsService
{
    private static readonly string[] Kinds = ["checkpoints", "dangerous-routes", "danger-zones"];
    public async Task<StatisticsOverview> GetOverviewAsync(StatisticsRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var range = Resolve(request, now);
        var sections = new List<StatisticsSection>();
        foreach (var kind in Kinds) sections.Add(await Section(kind, request, range, now, false, ct));
        return new(range, sections);
    }
    public async Task<StatisticsDetail> GetDetailAsync(string kind, StatisticsRequest request, CancellationToken ct)
    {
        if (!Kinds.Contains(kind)) throw new KeyNotFoundException("Map statistics type not found.");
        var now = clock.GetUtcNow();
        var range = Resolve(request, now);
        return new(range, await Section(kind, request, range, now, true, ct));
    }
    private static StatisticsRange Resolve(StatisticsRequest request, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);
        if (request.From.HasValue != request.To.HasValue) throw new ArgumentException("Provide both From and To dates.");
        var from = request.From ?? today.AddDays(-6); var to = request.To ?? today;
        if (from > to || to > today || to.DayNumber - from.DayNumber > 365 || from.Year < 2000)
            throw new ArgumentException("Select a valid date range of up to 366 days, ending no later than today.");
        if (request.Page is < 1 or > 1000000 || request.PageSize is < 1 or > 100)
            throw new ArgumentException("Page must be 1–1000000 and PageSize must be 1–100.");
        return new(from, to, "Asia/Ho_Chi_Minh", now.UtcDateTime);
    }
    private async Task<StatisticsSection> Section(string kind, StatisticsRequest request, StatisticsRange range, DateTimeOffset now, bool details, CancellationToken ct)
    {
        var days = range.To.DayNumber - range.From.DayNumber + 1;
        static DateTime Utc(DateOnly date) => new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
        var today = DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var start = Utc(range.From); var end = Utc(range.To.AddDays(1));
        var data = await repository.GetAsync(kind, start, end, start.AddDays(-days), Utc(monday), now.UtcDateTime, request.Page, request.PageSize, details, ct);
        var title = kind switch { "checkpoints" => "Checkpoint Statistics", "dangerous-routes" => "Dangerous Route Statistics", _ => "Danger Zone Statistics" };
        var metrics = new List<StatisticsMetric> {
            new("records", "Total records", data.Values["records"], "count", "Current database snapshot; all statuses"),
            new("total", "New in selected period", data.Total, "count"),
            new("previous", "New in previous period", data.PreviousTotal, "count"),
            new("difference", "Difference vs previous period", data.Total - data.PreviousTotal, "count"),
            new("periodGrowth", "Change vs previous period", data.PreviousTotal == 0 ? null : Math.Round((data.Total-data.PreviousTotal)*100m/data.PreviousTotal,1), "percent"),
            new("active", kind == "danger-zones" ? "Current active zones" : "Current public/active records", data.Values["active"], "count", "Current snapshot"),
            new("weekly", "New this week to date", data.Values["weekly"], "count", "Monday to generated time · UTC+7"),
            new("previousWeekly", "Previous comparable week", data.Values["previousWeekly"], "count"),
            new("weeklyDifference", "Weekly difference", data.Values["weeklyDifference"], "count"),
            new("weeklyGrowth", "Change vs last week", data.Values["weeklyGrowth"], "percent", "Same elapsed time last week; unavailable when previous count is zero")
        };
        foreach (var status in new[] { "pending", "approved", "rejected", "archived" })
            metrics.Add(new(status, $"Current {status}", data.Values[status], "count", "Current database snapshot"));
        var counts = data.Trend.ToDictionary(x => DateOnly.FromDateTime(x.Day), x => x.Count);
        var trend = Enumerable.Range(0, days).Select(i => range.From.AddDays(i)).Select(d => new StatisticsPoint(d, counts.GetValueOrDefault(d))).ToArray();
        var definition = "Totals/status/active KPIs are current snapshots of records still in the database, including pending/rejected/archived. New counts, daily trends, distributions and rows use CreatedAt in the selected UTC+7 dates [start,end), never UpdatedAt or relation counts. Previous period has equal calendar-day length. Weekly counts always use the current Monday-to-generated-time interval and exactly the same elapsed interval seven days earlier, independent of the date filter. Growth is null if the previous count is zero. Active follows the public map rule: approved with a non-null future ExpiresAt" + (kind == "danger-zones" ? "." : " and Visibility=public.");
        return new(kind, title, "Creation activity and current map record status.", data.Total, data.PreviousTotal,
            data.PreviousTotal == 0 ? null : Math.Round((data.Total-data.PreviousTotal)*100m/data.PreviousTotal,1),
            metrics, trend, data.Distributions.ToDictionary(x=>x.Key,x=>(IReadOnlyList<StatisticsBucket>)x.Value.Select(b=>new StatisticsBucket(b.Label,b.Count)).ToArray()),
            data.Rows.Select(x=>new StatisticsRow(x.Id,x.Name,x.Category,x.Status,x.At,null,null)).ToArray(), data.RowCount, request.Page, request.PageSize, definition);
    }
}
