using Moq;
using SOS.BLL.DTOs.Statistics;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;
[TestClass]
public sealed class StatisticsServiceTests
{
    private readonly Mock<IStatisticsRepository> repository = new();
    private StatisticsService Service() => new(repository.Object, new FixedTime());
    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 4, 18, 30, 0, TimeSpan.Zero);
    }
    [TestMethod]
    [TestCategory("UT159-C01")]
    public async Task DefaultRange_UsesVietnamMidnightAndFillsMissingDaysWithoutInventingGrowth()
    {
        repository.Setup(r => r.GetAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), 1, 20, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StatisticsData(7, 0, new[] { new StatisticsDayData(new DateTime(2026, 11, 1), 7) },
                new Dictionary<string, decimal?>(), new Dictionary<string, IReadOnlyList<StatisticsBucketData>>(), [], 7));
        var result = await Service().GetOverviewAsync(new(), default);
        Assert.AreEqual(new DateOnly(2026, 10, 30), result.Range.From);
        Assert.AreEqual(new DateOnly(2026, 11, 5), result.Range.To);
        Assert.AreEqual(4, result.Sections.Count);
        foreach (var section in result.Sections) {
            Assert.HasCount(7, section.Trend); Assert.AreEqual(7, section.Trend.Sum(p => p.Count)); Assert.IsNull(section.ChangePercent);
        }
        repository.Verify(r => r.GetAsync("sos", new DateTime(2026, 10, 29, 17, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 5, 17, 0, 0, DateTimeKind.Utc), new DateTime(2026, 10, 22, 17, 0, 0, DateTimeKind.Utc),
            1, 20, false, It.IsAny<CancellationToken>()), Times.Once);
    }
    [TestMethod]
    [TestCategory("UT159-C02")]
    public async Task RejectsPartialInvertedFutureOrExcessiveRangesBeforeQuerying()
    {
        foreach (var request in new[] {
            new StatisticsRequest(new(2026,11,1)), new StatisticsRequest(new(2026,11,4),new(2026,11,1)),
            new StatisticsRequest(new(2026,11,1),new(2026,11,6)), new StatisticsRequest(new(2025,1,1),new(2026,11,1)), new StatisticsRequest(Page: 0) })
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetOverviewAsync(request, default));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetDetailAsync("logs", new(), default));
        repository.VerifyNoOtherCalls();
    }
}
