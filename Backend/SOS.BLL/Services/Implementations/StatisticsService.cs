using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
namespace SOS.BLL.Services.Implementations;

public sealed class StatisticsService(IStatisticsRepository repository, TimeProvider clock) : IStatisticsService
{
    private static readonly string[] Kinds = ["sos", "users", "rescue", "false-sos"];
    public async Task<StatisticsOverview> GetDispatcherOverviewAsync(StatisticsRequest request, CancellationToken ct)
    {
        var range = ResolveRange(request);
        var sections = new List<StatisticsSection>();
        // Fixed server-side allowlist: never query or return user statistics.
        foreach (var kind in new[] { "sos", "rescue", "false-sos" })
            sections.Add(await Section(kind, request, range, false, ct));
        return new(range, sections);
    }
    public async Task<StatisticsOverview> GetOverviewAsync(StatisticsRequest request, CancellationToken ct)
    {
        var range = ResolveRange(request);
        var sections = new List<StatisticsSection>();
        // A scoped DbContext cannot execute concurrent queries.
        foreach (var kind in Kinds) sections.Add(await Section(kind, request, range, false, ct));
        return new(range, sections);
    }
    public async Task<StatisticsDetail> GetDetailAsync(string kind, StatisticsRequest request, CancellationToken ct)
    {
        if (!Kinds.Contains(kind)) throw new KeyNotFoundException("Statistics type not found.");
        var range = ResolveRange(request);
        return new(range, await Section(kind, request, range, true, ct));
    }
    private StatisticsRange ResolveRange(StatisticsRequest request)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        if (request.From.HasValue != request.To.HasValue) throw new ArgumentException("Provide both From and To dates.");
        var from = request.From ?? today.AddDays(-6); var to = request.To ?? today;
        if (from > to || to > today || to.DayNumber - from.DayNumber > 365 || from.Year < 2000)
            throw new ArgumentException("Select a valid date range of up to 366 days, ending no later than today.");
        if (request.Page is < 1 or > 1000000 || request.PageSize is < 1 or > 100)
            throw new ArgumentException("Page must be 1–1000000 and PageSize must be 1–100.");
        return new(from, to, "Asia/Ho_Chi_Minh", clock.GetUtcNow().UtcDateTime);
    }
    private async Task<StatisticsSection> Section(string kind, StatisticsRequest request, StatisticsRange range, bool details, CancellationToken ct)
    {
        var days = range.To.DayNumber - range.From.DayNumber + 1;
        var start = new DateTimeOffset(range.From.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
        var end = new DateTimeOffset(range.To.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
        var data = await repository.GetAsync(kind, start, end, start.AddDays(-days), request.Page, request.PageSize, details, ct);
        var definition = Describe(kind);
        var trend = data.Trend.ToDictionary(d => DateOnly.FromDateTime(d.Day), d => d.Count);
        var points = Enumerable.Range(0, days).Select(i => range.From.AddDays(i)).Select(d => new StatisticsPoint(d, trend.GetValueOrDefault(d))).ToArray();
        var metrics = MetricSpecs(kind).Select(m => new StatisticsMetric(m.Key, m.Label, data.Values.GetValueOrDefault(m.Key), m.Unit, m.Note)).ToArray();
        return new(kind, definition.Title, definition.Description, data.Total, data.PreviousTotal,
            data.PreviousTotal == 0 ? null : Math.Round((data.Total - data.PreviousTotal) * 100m / data.PreviousTotal, 1),
            metrics, points, data.Distributions.ToDictionary(p => p.Key, p => (IReadOnlyList<StatisticsBucket>)p.Value.Select(v => new StatisticsBucket(v.Label, v.Count)).ToArray()),
            data.Rows.Select(r => new StatisticsRow(r.Id, r.Name, r.Category, r.Status, r.At, r.Points, r.ResponseSeconds)).ToArray(),
            data.RowCount, request.Page, request.PageSize, definition.Definition);
    }
    private sealed record Spec(string Key, string Label, string Unit = "count", string? Note = null);
    private static Spec[] MetricSpecs(string kind) => kind switch {
        "sos" => [new("total", "SOS triggered"), new("open", "Still open"), new("resolved", "Resolved"), new("resolvedRate", "Resolved share", "percent")],
        "users" => [new("total", "New registrations"), new("accounts", "Total accounts", Note: "Current snapshot"), new("active", "Active accounts", Note: "Current account status"), new("supporters", "Supporters", Note: "Current snapshot"), new("verified", "eKYC approved", Note: "Accounts with an approved verification"), new("averageScore", "Average credibility", "points", "Current snapshot")],
        "rescue" => [new("total", "Rescue assignments"), new("completed", "Completed"), new("cancelled", "Cancelled"), new("completionRate", "Completion share", "percent"), new("responseSeconds", "Average response", "seconds", "Assignment to response; accepted or progressed assignments"), new("responseSamples", "Response samples")],
        _ => [new("total", "Confirmed false SOS"), new("falseRate", "Share of SOS triggered", "percent"), new("automatic", "Automatic decisions"), new("manual", "Staff decisions"), new("deducted", "Points deducted", "points")]
    };
    private static (string Title, string Description, string Definition) Describe(string kind) => kind switch {
        "sos" => ("Daily SOS Statistics", "Understand when help is needed.", "SOS triggered in the selected dates. Status and danger level reflect current records. Resolved share = resolved SOS / all SOS in this cohort; it is not a rescue success rate."),
        "users" => ("User Statistics", "Follow community growth and account health.", "The chart and table show registrations in the selected dates. Account, role, eKYC and credibility summaries are current snapshots across all application users; staff are excluded. Active means account status, not online activity."),
        "rescue" => ("Rescue Performance", "Track assignments, outcomes and first responses.", "Assignments created in the selected dates, with their current outcomes. Each assignment is counted separately, including multiple Supporters on one SOS. Completion share = completed / all assignments. Response time = RespondedAt − AssignedAt for accepted/en_route/arrived/completed assignments with valid timestamps; declined and cancelled requests are excluded."),
        _ => ("False SOS Statistics", "Review confirmed misuse of emergency alerts.", "Distinct SOS triggered in the selected dates with a current valid violation of CUSTOMER_FAKE_SOS. Pending reports do not qualify. Multiple reports count as one SOS. An SOS with any automatic violation is classified Automatic. Points show actual deductions on the qualifying violation records, not configured penalty amounts. Restored/invalidated violations no longer qualify.")
    };
}
