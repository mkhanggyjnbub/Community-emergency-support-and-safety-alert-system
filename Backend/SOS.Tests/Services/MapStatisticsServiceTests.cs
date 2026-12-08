using Moq;
using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class MapStatisticsServiceTests
{
    // Mục đích: thống kê checkpoint trả đúng loại, trạng thái và ngày tạo.
    [TestMethod]
    [TestCategory("UT265-01")]
    public Task UT265_01_GetDetailAsync_ValidRange_ReturnsCheckpointMetrics()
        => VerifyMapStatisticsAsync("checkpoints", "Checkpoint Statistics");

    // Mục đích: thống kê tuyến nguy hiểm trả đúng loại và số liệu hoạt động.
    [TestMethod]
    [TestCategory("UT265-02")]
    public Task UT265_02_GetDetailAsync_ValidRange_ReturnsRouteMetrics()
        => VerifyMapStatisticsAsync("dangerous-routes", "Dangerous Route Statistics");

    // Mục đích: thống kê vùng nguy hiểm trả đúng loại và số vùng đang hoạt động.
    [TestMethod]
    [TestCategory("UT265-03")]
    public Task UT265_03_GetDetailAsync_ValidRange_ReturnsZoneMetrics()
        => VerifyMapStatisticsAsync("danger-zones", "Danger Zone Statistics");

    private static async Task VerifyMapStatisticsAsync(string kind, string title)
    {
        // Arrange: đồng hồ cố định, repository giả trả một ngày có 3 bản ghi và snapshot 5 bản ghi.
        var repository = new Mock<IMapStatisticsRepository>();
        var values = new Dictionary<string, decimal?>
        {
            ["records"] = 5, ["active"] = 2, ["weekly"] = 3,
            ["previousWeekly"] = 1, ["weeklyDifference"] = 2, ["weeklyGrowth"] = 200,
            ["pending"] = 1, ["approved"] = 2, ["rejected"] = 1, ["archived"] = 1
        };
        repository.Setup(r => r.GetAsync(kind, It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                1, 20, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StatisticsData(3, 1,
                new[] { new StatisticsDayData(new DateTime(2026, 11, 1), 3) }, values,
                new Dictionary<string, IReadOnlyList<StatisticsBucketData>>(), [], 3));
        var service = new MapStatisticsService(repository.Object, new FixedTime());

        // Act: đọc chi tiết thống kê bản đồ theo đúng loại chức năng.
        var result = await service.GetDetailAsync(kind,
            new StatisticsRequest(new(2026, 11, 1), new(2026, 11, 4)), default);

        // Assert: tiêu đề, số mới, snapshot, trạng thái và trend đúng; truy vấn đúng một lần.
        Assert.AreEqual(kind, result.Section.Kind);
        Assert.AreEqual(title, result.Section.Title);
        Assert.AreEqual(3, result.Section.Total);
        Assert.AreEqual(4, result.Section.Trend.Count);
        Assert.AreEqual(3, result.Section.Trend.Sum(point => point.Count));
        Assert.AreEqual(5, result.Section.Metrics.Single(metric => metric.Key == "records").Value);
        Assert.AreEqual(2, result.Section.Metrics.Single(metric => metric.Key == "active").Value);
        Assert.AreEqual(1, result.Section.Metrics.Single(metric => metric.Key == "pending").Value);
        repository.Verify(r => r.GetAsync(kind, It.IsAny<DateTime>(), It.IsAny<DateTime>(),
            It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
            1, 20, true, It.IsAny<CancellationToken>()), Times.Once);
        repository.VerifyNoOtherCalls();
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 4, 18, 30, 0, TimeSpan.Zero);
    }
}
