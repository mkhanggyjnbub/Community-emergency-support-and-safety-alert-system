namespace SOS.BLL.DTOs.Statistics;
public sealed record StatisticsRequest(DateOnly? From = null, DateOnly? To = null, int Page = 1, int PageSize = 20);
public sealed record StatisticsRange(DateOnly From, DateOnly To, string TimeZone, DateTime GeneratedAt);
public sealed record StatisticsMetric(string Key, string Label, decimal? Value, string Unit, string? Note = null);
public sealed record StatisticsPoint(DateOnly Date, int Count);
public sealed record StatisticsBucket(string Label, int Count);
public sealed record StatisticsRow(Guid Id, string Name, string Category, string Status, DateTime At, int? Points, double? ResponseSeconds);
public sealed record StatisticsSection(string Kind, string Title, string Description, int Total, int PreviousTotal, decimal? ChangePercent,
    IReadOnlyList<StatisticsMetric> Metrics, IReadOnlyList<StatisticsPoint> Trend,
    IReadOnlyDictionary<string, IReadOnlyList<StatisticsBucket>> Distributions, IReadOnlyList<StatisticsRow> Rows,
    int RowCount, int Page, int PageSize, string Definition);
public sealed record StatisticsOverview(StatisticsRange Range, IReadOnlyList<StatisticsSection> Sections);
public sealed record StatisticsDetail(StatisticsRange Range, StatisticsSection Section);
