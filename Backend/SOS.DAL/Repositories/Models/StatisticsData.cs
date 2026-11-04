namespace SOS.DAL.Repositories.Models;

public sealed record StatisticsDayData(DateTime Day, int Count);
public sealed record StatisticsBucketData(string Label, int Count);
public sealed record StatisticsRowData(Guid Id, string Name, string Category, string Status, DateTime At, int? Points = null, double? ResponseSeconds = null);
public sealed record StatisticsData(int Total, int PreviousTotal, IReadOnlyList<StatisticsDayData> Trend,
    IReadOnlyDictionary<string, decimal?> Values, IReadOnlyDictionary<string, IReadOnlyList<StatisticsBucketData>> Distributions,
    IReadOnlyList<StatisticsRowData> Rows, int RowCount);
