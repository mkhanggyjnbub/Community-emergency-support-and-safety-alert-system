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
    /// <summary>
    /// UT159-01 - Tổng quan thống kê: ngày mặc định, dữ liệu ngày thưa và đồng hồ cố định.
    /// Kỳ vọng: dùng mốc nửa đêm Việt Nam, đủ bảy ngày và không tự tạo tăng trưởng;
    /// loại Normal; BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT115-01")]
    public async Task UT115_01_GetOverviewAsync_DefaultRange_FillsDaysWithoutGrowth()
    {
        // Arrange: Repository trả một ngày có dữ liệu trong khoảng mặc định.
        repository.Setup(r => r.GetAsync(It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), 1, 20, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StatisticsData(7, 0, new[] { new StatisticsDayData(new DateTime(2026, 11, 1), 7) },
                new Dictionary<string, decimal?>(), new Dictionary<string, IReadOnlyList<StatisticsBucketData>>(), [], 7));
        // Act: Yêu cầu tổng quan không truyền khoảng ngày.
        var result = await Service().GetOverviewAsync(new(), default);
        // Assert: Kiểm tra khoảng ngày, tổng theo ngày và tham số UTC chuyển cho repository.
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
    /// <summary>UT159-02 - Tổng quan thống kê: chỉ có ngày bắt đầu; phải từ chối trước truy vấn (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT115-02")]
    public async Task UT115_02_GetOverviewAsync_PartialRange_RejectsBeforeQuery()
        => await AssertInvalidOverviewRequestAsync(new StatisticsRequest(new(2026, 11, 1)));

    /// <summary>UT159-03 - Tổng quan thống kê: ngày kết thúc trước ngày bắt đầu; phải từ chối (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT115-03")]
    public async Task UT115_03_GetOverviewAsync_InvertedRange_RejectsBeforeQuery()
        => await AssertInvalidOverviewRequestAsync(new StatisticsRequest(new(2026, 11, 4), new(2026, 11, 1)));

    /// <summary>UT159-04 - Tổng quan thống kê: khoảng có ngày tương lai; phải từ chối (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT115-04")]
    public async Task UT115_04_GetOverviewAsync_FutureRange_RejectsBeforeQuery()
        => await AssertInvalidOverviewRequestAsync(new StatisticsRequest(new(2026, 11, 1), new(2026, 11, 6)));

    /// <summary>UT159-05 - Tổng quan thống kê: khoảng quá dài; phải từ chối (Boundary).</summary>
    [TestMethod]
    [TestCategory("UT115-05")]
    public async Task UT115_05_GetOverviewAsync_ExcessiveRange_RejectsBeforeQuery()
        => await AssertInvalidOverviewRequestAsync(new StatisticsRequest(new(2025, 1, 1), new(2026, 11, 1)));

    /// <summary>UT159-06 - Tổng quan thống kê: số trang bằng 0; phải từ chối (Boundary).</summary>
    [TestMethod]
    [TestCategory("UT115-06")]
    public async Task UT115_06_GetOverviewAsync_ZeroPage_RejectsBeforeQuery()
        => await AssertInvalidOverviewRequestAsync(new StatisticsRequest(Page: 0));

    /// <summary>UT159-07 - Chi tiết thống kê: loại logs không hỗ trợ; phải từ chối (Abnormal).</summary>
    [TestMethod]
    [TestCategory("UT115-07")]
    public async Task UT115_07_GetOverviewAsync_UnknownKind_RejectsBeforeQuery()
    {
        // Arrange: Dịch vụ dùng repository giả, không hỗ trợ loại thống kê logs.
        // Act: Yêu cầu chi tiết với loại không có trong danh sách cho phép.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetDetailAsync("logs", new(), default));
        // Assert: Không truy vấn repository khi loại thống kê không hợp lệ.
        repository.VerifyNoOtherCalls();
    }

    // Mục đích: thống kê SOS theo ngày chỉ truy vấn loại sos và trả chuỗi ngày hợp lệ.
    [TestMethod]
    [TestCategory("UT328-01")]
    public Task UT328_01_GetDetailAsync_ValidRange_ReturnsSosSection()
        => VerifyStatisticsDetailAsync("sos", "Daily SOS Statistics", "total");

    // Mục đích: thống kê tài khoản dùng số liệu users và nhãn vai trò hiện hành.
    [TestMethod]
    [TestCategory("UT328-02")]
    public Task UT328_02_GetDetailAsync_ValidRange_ReturnsUserSection()
        => VerifyStatisticsDetailAsync("users", "User Statistics", "accounts");

    // Mục đích: thống kê cứu hộ hiển thị chỉ số thời gian phản hồi.
    [TestMethod]
    [TestCategory("UT328-03")]
    public Task UT328_03_GetDetailAsync_ValidRange_ReturnsResponseMetric()
        => VerifyStatisticsDetailAsync("rescue", "Rescue Performance", "responseSeconds");

    // Mục đích: thống kê SOS giả hiển thị số lần vi phạm đã xác nhận.
    [TestMethod]
    [TestCategory("UT328-04")]
    public Task UT328_04_GetDetailAsync_ValidRange_ReturnsFalseSosSection()
        => VerifyStatisticsDetailAsync("false-sos", "False SOS Statistics", "automatic");

    private async Task VerifyStatisticsDetailAsync(string kind, string title, string metricKey)
    {
        // Arrange: repository trả một điểm dữ liệu và tổng số 3 trong khoảng ngày được chọn.
        repository.Setup(r => r.GetAsync(kind, It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                It.IsAny<DateTime>(), 1, 20, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StatisticsData(3, 0,
                new[] { new StatisticsDayData(new DateTime(2026, 11, 1), 3) },
                new Dictionary<string, decimal?> { [metricKey] = 3 },
                new Dictionary<string, IReadOnlyList<StatisticsBucketData>>(), [], 3));

        // Act: đọc chi tiết thống kê theo đúng loại chức năng.
        var result = await Service().GetDetailAsync(kind,
            new StatisticsRequest(new(2026, 11, 1), new(2026, 11, 4)), default);

        // Assert: loại, nhãn, tổng, trend và metric đúng; chỉ truy vấn đúng loại.
        Assert.AreEqual(kind, result.Section.Kind);
        Assert.AreEqual(title, result.Section.Title);
        Assert.AreEqual(3, result.Section.Total);
        Assert.AreEqual(4, result.Section.Trend.Count);
        Assert.AreEqual(3, result.Section.Trend.Sum(point => point.Count));
        Assert.AreEqual(3, result.Section.Metrics.Single(metric => metric.Key == metricKey).Value);
        repository.Verify(r => r.GetAsync(kind, It.IsAny<DateTime>(), It.IsAny<DateTime>(),
            It.IsAny<DateTime>(), 1, 20, true, It.IsAny<CancellationToken>()), Times.Once);
        repository.VerifyNoOtherCalls();
    }

    private async Task AssertInvalidOverviewRequestAsync(StatisticsRequest request)
    {
        // Arrange: Dùng đồng hồ cố định và repository giả chưa được gọi.
        // Act: Yêu cầu tổng quan với một đầu vào ngày hoặc phân trang không hợp lệ.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetOverviewAsync(request, default));
        // Assert: Lỗi được phát hiện trước bất kỳ truy vấn dữ liệu nào.
        repository.VerifyNoOtherCalls();
    }
}
