using Moq;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class MapCreatorProfileServiceTests
{
    // Mục đích: người tạo xem được hồ sơ của mình trên điểm bản đồ đang chờ duyệt.
    [TestMethod]
    [TestCategory("UT242-01")]
    public Task UT242_01_GetAsync_OwnPendingCheckpoint_ReturnsProfile()
        => VerifyPendingCheckpointProfileAsync(true);

    // Mục đích: người khác không xem được hồ sơ người tạo qua điểm đang chờ duyệt.
    [TestMethod]
    [TestCategory("UT242-02")]
    public Task UT242_02_GetAsync_ForeignPendingCheckpoint_RejectsLookup()
        => VerifyPendingCheckpointProfileAsync(false);

    private static async Task VerifyPendingCheckpointProfileAsync(bool isOwner)
    {
        // Arrange: tạo điểm đang chờ duyệt và người tạo trong repository giả lập.
        var checkpointId = Guid.NewGuid();
        var creator = new AppUser
        {
            AppUserId = Guid.NewGuid(), FullName = "Creator", UserType = "Supporter",
            Status = "active", Address = "Cần Thơ"
        };
        var checkpoints = new Mock<ICheckpointRepository>();
        checkpoints.Setup(repository => repository.GetDetailAsync(checkpointId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CheckpointData(checkpointId, null, "Checkpoint", null, 10, 106, "medium",
                "pending", null, null, creator.AppUserId, null, null, creator.FullName, null, null,
                DateTime.UtcNow, DateTime.UtcNow));
        var users = new Mock<IUserRepository>();
        users.Setup(repository => repository.FirstOrDefaultAsync(
            It.IsAny<System.Linq.Expressions.Expression<Func<AppUser, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(creator);
        var service = new MapCreatorProfileService(checkpoints.Object, Mock.Of<IDangerousRouteRepository>(),
            Mock.Of<IDangerZoneRepository>(), Mock.Of<ICommentRepository>(), users.Object,
            Mock.Of<IStaffRepository>(), Mock.Of<IGenericRepository<EkycVerification>>());

        if (isOwner)
        {
            // Act: người tạo truy vấn hồ sơ qua điểm của mình.
            var profile = await service.GetAsync("checkpoint", checkpointId, creator.AppUserId, "USER", "Supporter", default);
            // Assert: địa chỉ hồ sơ được trả về đúng.
            Assert.AreEqual(creator.Address, profile.Address);
        }
        else
        {
            // Act: người dùng khác truy vấn hồ sơ qua điểm chưa duyệt.
            // Assert: truy vấn bị từ chối trước khi tra cứu người tạo.
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                service.GetAsync("checkpoint", checkpointId, Guid.NewGuid(), "USER", "Customer", default));
            users.VerifyNoOtherCalls();
        }
    }
}
