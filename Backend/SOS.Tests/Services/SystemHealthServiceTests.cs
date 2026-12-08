using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SystemHealthServiceTests
{
    /// <summary>
    /// UT053-01 - Kiểm tra kết nối cơ sở dữ liệu: repository trả true.
    /// Kỳ vọng: dịch vụ trả true và gọi repository đúng một lần; loại Normal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT346-01")]
    public async Task UT346_01_CheckDatabaseConnectionAsync_Available_ReturnsTrue()
    {
        // Arrange: Repository giả báo kết nối thành công.
        var repository = new DatabaseHealthRepositoryStub(true);
        var service = new SystemHealthService(repository);

        // Act: Dịch vụ kiểm tra khả năng kết nối.
        var connected = await service.CanConnectToDatabaseAsync();

        // Assert: Kết quả đúng và chỉ một lần gọi xuống repository.
        Assert.IsTrue(connected);
        Assert.AreEqual(1, repository.CallCount);
    }

    /// <summary>
    /// UT053-02 - Kiểm tra kết nối cơ sở dữ liệu: repository trả false.
    /// Kỳ vọng: dịch vụ trả false và gọi repository một lần; loại Abnormal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT346-02")]
    public async Task UT346_02_CheckDatabaseConnectionAsync_Unavailable_ReturnsFalse()
    {
        // Arrange: Repository giả báo không có kết nối.
        var repository = new DatabaseHealthRepositoryStub(false);

        // Act: Dịch vụ chuyển tiếp kết quả kiểm tra.
        var connected = await new SystemHealthService(repository).CanConnectToDatabaseAsync();

        // Assert: Không tự biến false thành lỗi và không gọi repository lặp.
        Assert.IsFalse(connected);
        Assert.AreEqual(1, repository.CallCount);
    }

    /// <summary>
    /// UT053-03 - Kiểm tra kết nối cơ sở dữ liệu: repository ném lỗi hạ tầng.
    /// Kỳ vọng: dịch vụ truyền nguyên lỗi sau một lần gọi; loại Abnormal;
    /// BR: chưa đối chiếu.
    /// </summary>
    [TestMethod]
    [TestCategory("UT346-03")]
    public async Task UT346_03_CheckDatabaseConnectionAsync_RepositoryFails_PropagatesException()
    {
        // Arrange: Repository giả ném InvalidOperationException với thông điệp xác định.
        var repository = new DatabaseHealthRepositoryStub(false,
            new InvalidOperationException("health query failed"));

        // Act: Gọi dịch vụ và thu lỗi từ repository.
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            new SystemHealthService(repository).CanConnectToDatabaseAsync());

        // Assert: Giữ đúng loại lỗi, thông điệp và số lần gọi.
        Assert.AreEqual("health query failed", exception.Message);
        Assert.AreEqual(1, repository.CallCount);
    }

    private sealed class DatabaseHealthRepositoryStub(bool result, Exception? failure = null) : IDatabaseHealthRepository
    {
        public int CallCount { get; private set; }

        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            if (failure is not null) throw failure;
            return Task.FromResult(result);
        }
    }
}
