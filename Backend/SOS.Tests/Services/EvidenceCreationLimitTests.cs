using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.DAL.Repositories.Implementations;

namespace SOS.Tests.Services;

[TestClass]
public sealed class EvidenceCreationLimitTests
{
    private static readonly DateTime Now = new(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

    // Mục đích: chặn lần tạo bằng chứng thứ tư trong mười phút và mở lại khi lượt cũ nhất hết hạn.
    [TestMethod]
    [TestCategory("UT372-01")]
    public void UT372_01_RetryAfterSeconds_ThreeRecentCreations_ReturnsRetryDelay()
    {
        // Arrange: Ba bằng chứng đã tạo cách hiện tại 1, 3 và 7 phút.
        var recent = new[] { Now.AddMinutes(-1), Now.AddMinutes(-3), Now.AddMinutes(-7) };

        // Act: Tính thời gian chờ ở hiện tại và sau thêm ba phút.
        var retryNow = EvidenceRepository.RetryAfterSeconds(recent, Now);
        var retryAtExpiry = EvidenceRepository.RetryAfterSeconds(recent, Now.AddMinutes(3));

        // Assert: Phải chờ 180 giây, rồi được phép tạo tiếp khi mốc mười phút kết thúc.
        Assert.AreEqual(180, retryNow);
        Assert.IsNull(retryAtExpiry);
    }

    // Mục đích: áp dụng giới hạn mười bằng chứng trong cửa sổ 24 giờ.
    [TestMethod]
    [TestCategory("UT372-02")]
    public void UT372_02_RetryAfterSeconds_TenCreationsInDay_ReturnsRetryDelay()
    {
        // Arrange: Mười bằng chứng đã tạo trong mười giờ gần nhất.
        var recent = Enumerable.Range(1, 10)
            .Select(index => Now.AddHours(-index)).ToArray();

        // Act: Tính khoảng chờ còn lại của giới hạn theo ngày.
        var retryAfter = EvidenceRepository.RetryAfterSeconds(recent, Now);

        // Assert: Lượt cũ nhất còn 14 giờ trong cửa sổ 24 giờ.
        Assert.AreEqual(14 * 3600, retryAfter);
    }

    // Mục đích: không chặn tạo bằng chứng khi số lượt còn dưới ngưỡng hoặc đã quá hạn.
    [TestMethod]
    [TestCategory("UT372-03")]
    public void UT372_03_RetryAfterSeconds_FewerOrOldCreations_AllowsNewEvidence()
    {
        // Arrange: Hai lượt gần đây và một lượt từ hai ngày trước.
        var recent = new[] { Now.AddMinutes(-1), Now.AddMinutes(-2), Now.AddDays(-2) };

        // Act: Tính giới hạn tạo bằng chứng.
        var retryAfter = EvidenceRepository.RetryAfterSeconds(recent, Now);

        // Assert: Không áp dụng thời gian chờ.
        Assert.IsNull(retryAfter);
    }

    // Mục đích: xác minh đúng hai ranh giới của cửa sổ mười phút và 24 giờ.
    [TestMethod]
    [TestCategory("UT372-04")]
    public void UT372_04_RetryAfterSeconds_CreationsAtWindowBoundaries_AllowNewEvidence()
    {
        // Arrange: Một lượt đúng mốc mười phút, một lượt đúng mốc 24 giờ và hai lượt mới.
        var recent = new[] { Now.AddMinutes(-1), Now.AddMinutes(-2), Now.AddMinutes(-10), Now.AddHours(-24) };

        // Act: Tính giới hạn tại đúng thời điểm hết hạn của hai cửa sổ.
        var retryAfter = EvidenceRepository.RetryAfterSeconds(recent, Now);

        // Assert: Hai lượt ở ranh giới không tính vào quota đang hoạt động.
        Assert.IsNull(retryAfter);
    }
}
