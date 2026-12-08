using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Options;
using SOS.BLL.Services.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CommentViewDeleteServiceTests
{
    private readonly Guid _targetId = Guid.NewGuid();
    private readonly Guid _commentId = Guid.NewGuid();
    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly Mock<ICommentRepository> _repository = new();
    private readonly Mock<ICommentRateLimitStore> _rateLimitStore = new();
    private readonly Mock<ICommentModerationClient> _moderation = new();

    private CommentService Service() => new(
        _repository.Object,
        _rateLimitStore.Object,
        Options.Create(new CommentRateLimitOptions()),
        _moderation.Object);

    private void Target(string status = "approved") => _repository
        .Setup(x => x.FindTargetAsync("checkpoint", _targetId, It.IsAny<CancellationToken>()))
        .ReturnsAsync(new CommentTargetData("checkpoint", _targetId, status));

    private CommentData Published() => new(
        _commentId, _ownerId, "Owner", null, "Customer", _targetId, null, null,
        null, "Safe route", "published", DateTime.UtcNow, DateTime.UtcNow, 0);

    private void Deletable(string status = "published") => _repository
        .Setup(x => x.GetDeleteDataAsync(_commentId, It.IsAny<CancellationToken>()))
        .ReturnsAsync(new CommentDeleteData(_commentId, _ownerId, status, "checkpoint", _targetId, "Safe route"));

    // Mục đích: người dùng xem được bình luận công khai của điểm bản đồ hợp lệ.
    [TestMethod]
    [TestCategory("UT211-01")]
    public async Task UT211_01_GetAsync_ApprovedTarget_ReturnsPublishedComments()
    {
        // Arrange: Điểm đã duyệt và repository trả một bình luận published.
        Target();
        _repository.Setup(x => x.GetPublishedAsync("checkpoint", _targetId, 1, 10, false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<CommentData>)new List<CommentData> { Published() }, 1));

        // Act: Chủ bình luận xem trang đầu.
        var result = await Service().GetAsync(
            new CommentListRequest("checkpoint", _targetId), _ownerId, "Customer", default);

        // Assert: Trả đúng bình luận và cho phép chủ sở hữu xóa.
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual(_commentId, result.Items[0].CommentId);
        Assert.IsTrue(result.Items[0].CanDelete);
    }

    // Mục đích: khách hàng không được xem bình luận của điểm chưa công khai.
    [TestMethod]
    [TestCategory("UT211-02")]
    public async Task UT211_02_GetAsync_HiddenTargetForCustomer_RejectsBeforeListing()
    {
        // Arrange: Điểm đang chờ duyệt.
        Target("pending");

        // Act: Khách hàng yêu cầu xem bình luận.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().GetAsync(
            new CommentListRequest("checkpoint", _targetId), _ownerId, "Customer", default));

        // Assert: Không đọc bình luận từ repository.
        _repository.Verify(x => x.GetPublishedAsync(It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: Map Moderator có thể xem danh sách bình luận của điểm chưa công khai.
    [TestMethod]
    [TestCategory("UT211-03")]
    public async Task UT211_03_GetAsync_HiddenTargetForModerator_AllowsListing()
    {
        // Arrange: Điểm đang chờ duyệt và danh sách bình luận công khai rỗng.
        Target("pending");
        _repository.Setup(x => x.GetPublishedAsync("checkpoint", _targetId, 1, 10, false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<CommentData>)Array.Empty<CommentData>(), 0));

        // Act: Map Moderator yêu cầu xem danh sách.
        var result = await Service().GetAsync(
            new CommentListRequest("checkpoint", _targetId), Guid.NewGuid(), "MapModerator", default);

        // Assert: Yêu cầu được thực thi và trả danh sách rỗng.
        Assert.AreEqual(0, result.Items.Count);
        _repository.Verify(x => x.GetPublishedAsync("checkpoint", _targetId, 1, 10, false,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // Mục đích: giới hạn page size và chuẩn hóa số trang trước khi truy vấn.
    [TestMethod]
    [TestCategory("UT211-04")]
    public async Task UT211_04_GetAsync_OversizedPageSize_ClampsToFifty()
    {
        // Arrange: Điểm hợp lệ; yêu cầu trang 0 với page size 999 và sắp xếp cũ nhất.
        Target();
        _repository.Setup(x => x.GetPublishedAsync("checkpoint", _targetId, 1, 50, true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<CommentData>)Array.Empty<CommentData>(), 0));

        // Act: Xem danh sách với thông số ngoài giới hạn.
        var result = await Service().GetAsync(
            new CommentListRequest("checkpoint", _targetId, 0, 999, "oldest"), _ownerId, "Customer", default);

        // Assert: Repository chỉ nhận trang 1, tối đa 50 bình luận, thứ tự cũ nhất.
        Assert.AreEqual(1, result.Page);
        Assert.AreEqual(50, result.PageSize);
        _repository.Verify(x => x.GetPublishedAsync("checkpoint", _targetId, 1, 50, true,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // Mục đích: chủ sở hữu xóa mềm bình luận của chính mình.
    [TestMethod]
    [TestCategory("UT210-01")]
    public async Task UT210_01_DeleteAsync_OwnerRequest_SoftDeletesComment()
    {
        // Arrange: Bình luận published thuộc người dùng và repository chấp nhận xóa mềm.
        Deletable();
        _repository.Setup(x => x.SoftDeleteAsync(_commentId, _ownerId, null, null,
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _rateLimitStore.Setup(x => x.RemoveDuplicateAsync(_ownerId, "checkpoint", _targetId,
                It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act: Chủ sở hữu xóa bình luận.
        await Service().DeleteAsync(_commentId, _ownerId, "Customer", false, null, default);

        // Assert: Xóa mềm ghi đúng actor và giải phóng khóa nội dung trùng.
        _repository.Verify(x => x.SoftDeleteAsync(_commentId, _ownerId, null, null,
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        _rateLimitStore.Verify(x => x.RemoveDuplicateAsync(_ownerId, "checkpoint", _targetId,
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // Mục đích: khách hàng khác không thể xóa bình luận của chủ sở hữu.
    [TestMethod]
    [TestCategory("UT210-02")]
    public async Task UT210_02_DeleteAsync_ForeignCustomer_RejectsWithoutWrite()
    {
        // Arrange: Bình luận published thuộc người dùng khác.
        Deletable();

        // Act: Khách hàng không phải chủ sở hữu yêu cầu xóa.
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => Service().DeleteAsync(
            _commentId, Guid.NewGuid(), "Customer", false, null, default));

        // Assert: Không gọi thao tác xóa mềm.
        _repository.Verify(x => x.SoftDeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(),
            It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: Map Moderator phải cung cấp lý do khi xóa bình luận.
    [TestMethod]
    [TestCategory("UT210-03")]
    public async Task UT210_03_DeleteAsync_ModeratorWithoutReason_RejectsWithoutWrite()
    {
        // Arrange: Bình luận published và tài khoản Map Moderator hợp lệ.
        Deletable();

        // Act: Moderator yêu cầu xóa nhưng không ghi lý do.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().DeleteAsync(
            _commentId, Guid.NewGuid(), "MapModerator", true, "  ", default));

        // Assert: Repository không nhận thao tác xóa.
        _repository.Verify(x => x.SoftDeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(),
            It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Mục đích: Moderator xóa mềm với lý do được chuẩn hóa và actor phục vụ audit.
    [TestMethod]
    [TestCategory("UT210-04")]
    public async Task UT210_04_DeleteAsync_ModeratorWithReason_RecordsAuditActor()
    {
        // Arrange: Bình luận published và repository chấp nhận xóa mềm.
        Deletable();
        var moderatorId = Guid.NewGuid();
        _repository.Setup(x => x.SoftDeleteAsync(_commentId, null, moderatorId, "spam",
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _rateLimitStore.Setup(x => x.RemoveDuplicateAsync(_ownerId, "checkpoint", _targetId,
                It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act: Moderator xóa với lý do có khoảng trắng thừa.
        await Service().DeleteAsync(_commentId, moderatorId, "MapModerator", true, "  spam  ", default);

        // Assert: Repository ghi đúng staff ID và lý do đã trim.
        _repository.Verify(x => x.SoftDeleteAsync(_commentId, null, moderatorId, "spam",
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // Mục đích: bình luận không còn published không được xóa lần nữa.
    [TestMethod]
    [TestCategory("UT210-05")]
    public async Task UT210_05_DeleteAsync_UnpublishedComment_RejectsWithoutWrite()
    {
        // Arrange: Bình luận đã ở trạng thái deleted.
        Deletable("deleted");

        // Act: Chủ sở hữu yêu cầu xóa lần nữa.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().DeleteAsync(
            _commentId, _ownerId, "Customer", false, null, default));

        // Assert: Không ghi thêm thao tác xóa mềm.
        _repository.Verify(x => x.SoftDeleteAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(),
            It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<DateTime>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }
}
