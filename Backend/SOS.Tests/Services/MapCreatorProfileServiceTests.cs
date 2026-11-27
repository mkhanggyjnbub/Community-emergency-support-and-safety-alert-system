using Moq;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class MapCreatorProfileServiceTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PendingCheckpointProfileIsAvailableOnlyToItsOwnerAmongUsers(bool isOwner)
    {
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
            var profile = await service.GetAsync("checkpoint", checkpointId, creator.AppUserId, "USER", "Supporter", default);
            Assert.AreEqual(creator.Address, profile.Address);
        }
        else
        {
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                service.GetAsync("checkpoint", checkpointId, Guid.NewGuid(), "USER", "Customer", default));
            users.VerifyNoOtherCalls();
        }
    }
}
