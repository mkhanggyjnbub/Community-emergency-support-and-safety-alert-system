using Microsoft.Extensions.Options;
using Moq;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.Options;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Models;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class CommentRateLimitServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _targetId = Guid.NewGuid();
    private readonly Mock<ICommentRepository> _repository = new();
    private readonly Mock<ICommentRateLimitStore> _rateLimitStore = new();
    private readonly Mock<ICommentModerationClient> _moderation = new();

    [TestInitialize]
    public void Initialize()
    {
        _rateLimitStore.Setup(item => item.RenewAsync(It.IsAny<CommentRateLimitReservation>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome.Renewed));
        _rateLimitStore.Setup(item => item.CompleteAsync(
                It.IsAny<CommentRateLimitReservation>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.Completed));
        _moderation.Setup(item => item.AnalyzeAsync(It.IsAny<CommentModerationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentModerationAnalysis(new([], "ALLOW", 0.95m, "Nội dung phù hợp."), "test-model", DateTime.UtcNow));
        _repository
            .Setup(item => item.FindTargetAsync("checkpoint", _targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentTargetData("checkpoint", _targetId, "approved"));
        _repository
            .Setup(item => item.GetRecentContentsAsync(
                _userId,
                "checkpoint",
                _targetId,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    // Chức năng: tạo bình luận đầu tiên. Arrange: đối tượng hợp lệ và quota Redis còn chỗ.
    // Act: gửi nội dung có khoảng trắng thừa. Assert: lưu đúng một bình luận, hoàn tất reservation và trả cấu hình cooldown 10 giây.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-12.02-07.
    [TestCategory("UT209-01")]
    public async Task UT209_01_CreateAsync_FirstEligibleRequest_PersistsAndCompletesReservation()
    {
        var reservation = Reservation();
        _rateLimitStore
            .Setup(item => item.TryReserveAsync(
                It.Is<CommentRateLimitRequest>(request =>
                    request.UserId == _userId &&
                    request.TargetId == _targetId &&
                    request.CooldownSeconds == 10 &&
                    request.ShortTermLimit == 15 &&
                    request.ShortTermWindowSeconds == 600 &&
                    request.MaxRetryAfterSeconds == 30 &&
                    request.ContentHash.Length == 64),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(
                CommentRateLimitOutcome.Accepted,
                Reservation: reservation));
        _repository
            .Setup(item => item.CreateAsync(
                _userId,
                "checkpoint",
                _targetId,
                null,
                "First comment",
                It.IsAny<DateTime>(),
                It.IsAny<CommentModerationAnalysis>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommentData("First comment"));

        var created = await Service().CreateAsync(
            _userId,
            new CreateCommentRequest("checkpoint", _targetId, "  First comment  "),
            default);

        Assert.AreEqual("First comment", created.Content);
        Assert.AreEqual(10, created.CooldownSeconds);
        _repository.Verify(item => item.CreateAsync(
            _userId, "checkpoint", _targetId, null, "First comment", It.IsAny<DateTime>(),
            It.IsAny<CommentModerationAnalysis>(), It.IsAny<CancellationToken>()), Times.Once);
        _rateLimitStore.Verify(item => item.CompleteAsync(reservation, CancellationToken.None), Times.Once);
        _rateLimitStore.Verify(item => item.ReleaseAsync(
            It.IsAny<CommentRateLimitReservation>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: tạo bình luận khi hết hạn mức. Arrange: store báo RateLimited và thời gian chờ 27 giây.
    // Act: gửi bình luận. Assert: trả đúng Retry-After và không ghi dữ liệu bình luận.
    [TestMethod]
    [TestCategory("UT209-03")]
    public async Task UT209_03_CreateAsync_QuotaExceeded_ReturnsRetryAfterWithoutPersisting()
    {
        _rateLimitStore
            .Setup(item => item.TryReserveAsync(
                It.IsAny<CommentRateLimitRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.RateLimited, 27));

        var exception = await Assert.ThrowsExactlyAsync<CommentRateLimitExceededException>(() =>
            Service().CreateAsync(
                _userId,
                new CreateCommentRequest("checkpoint", _targetId, "Another comment"),
                default));

        Assert.AreEqual(27, exception.RetryAfterSeconds);
        _repository.Verify(item => item.CreateAsync(
            It.IsAny<Guid>(),
            It.IsAny<string>(),
            It.IsAny<Guid>(),
            It.IsAny<Guid?>(),
            It.IsAny<string>(),
            It.IsAny<DateTime>(),
            It.IsAny<CommentModerationAnalysis>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: chống bình luận trùng nội dung. Arrange: bình luận cũ có Unicode toàn chiều rộng và ký tự ẩn.
    // Act: gửi nội dung tương đương sau chuẩn hóa. Assert: từ chối trước khi cấp reservation.
    [TestMethod]
    [TestCategory("UT209-04")]
    public async Task UT209_04_CreateAsync_NormalizedDuplicate_RejectsBeforeReservation()
    {
        _repository
            .Setup(item => item.GetRecentContentsAsync(
                _userId,
                "checkpoint",
                _targetId,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(["ＳＯＳ\u200B   HERE"]);

        await Assert.ThrowsExactlyAsync<DuplicateCommentException>(() =>
            Service().CreateAsync(
                _userId,
                new CreateCommentRequest("checkpoint", _targetId, "sos here"),
                default));

        _rateLimitStore.Verify(item => item.TryReserveAsync(
            It.IsAny<CommentRateLimitRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: tạo bình luận khi store không khả dụng. Arrange: Redis báo Unavailable.
    // Act: gửi bình luận. Assert: từ chối để không vượt hạn mức khi không thể xác nhận quota.
    [TestMethod]
    [TestCategory("UT209-05")]
    public async Task UT209_05_CreateAsync_RateLimitStoreUnavailable_FailsClosed()
    {
        _rateLimitStore
            .Setup(item => item.TryReserveAsync(
                It.IsAny<CommentRateLimitRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Unavailable));

        await Assert.ThrowsExactlyAsync<CommentRateLimitUnavailableException>(() =>
            Service().CreateAsync(
                _userId,
                new CreateCommentRequest("checkpoint", _targetId, "Comment"),
                default));
    }

    // Chức năng: trả reservation khi ghi dữ liệu thất bại. Arrange: quota đã cấp nhưng repository ném lỗi.
    // Act: gửi bình luận. Assert: truyền lỗi, trả reservation và không tính lượt thành công.
    [TestMethod]
    [TestCategory("UT209-06")]
    public async Task UT209_06_CreateAsync_DatabaseWriteFails_ReleasesReservation()
    {
        var reservation = Reservation();
        _rateLimitStore
            .Setup(item => item.TryReserveAsync(
                It.IsAny<CommentRateLimitRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(
                CommentRateLimitOutcome.Accepted,
                Reservation: reservation));
        _repository
            .Setup(item => item.CreateAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<Guid>(),
                It.IsAny<Guid?>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<CommentModerationAnalysis>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database unavailable."));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().CreateAsync(
                _userId,
                new CreateCommentRequest("checkpoint", _targetId, "Comment"),
                default));

        _rateLimitStore.Verify(item => item.ReleaseAsync(reservation, CancellationToken.None), Times.Once);
    }

    private CommentService Service(ICommentRateLimitCompletionQueue? completionQueue = null) => new(
        _repository.Object,
        _rateLimitStore.Object,
        Options.Create(new CommentRateLimitOptions()),
        _moderation.Object,
        TimeProvider.System,
        completionQueue: completionQueue,
        redisOptions: Options.Create(new RedisOptions()));

    // Chức năng: kiểm tra đầu vào bình luận. Arrange: nội dung rỗng.
    // Act: yêu cầu tạo bình luận. Assert: từ chối trước kiểm duyệt và quota.
    [TestMethod]
    [TestCategory("UT209-07")]
    public Task UT209_07_CreateAsync_EmptyContent_RejectsBeforeModerationAndQuota() =>
        AssertInvalidEmptyContentAsync("");

    // Chức năng: kiểm tra đầu vào bình luận. Arrange: nội dung chỉ gồm dấu cách.
    // Act: yêu cầu tạo bình luận. Assert: từ chối trước kiểm duyệt và quota.
    [TestMethod]
    [TestCategory("UT209-08")]
    public Task UT209_08_CreateAsync_SpacesOnly_RejectsBeforeModerationAndQuota() =>
        AssertInvalidEmptyContentAsync("   ");

    // Chức năng: kiểm tra đầu vào bình luận. Arrange: nội dung chỉ gồm tab và ký tự xuống dòng.
    // Act: yêu cầu tạo bình luận. Assert: từ chối trước kiểm duyệt và quota.
    [TestMethod]
    [TestCategory("UT209-09")]
    public Task UT209_09_CreateAsync_ControlWhitespaceOnly_RejectsBeforeModerationAndQuota() =>
        AssertInvalidEmptyContentAsync("\t\r\n");

    private async Task AssertInvalidEmptyContentAsync(string content)
    {
        await Assert.ThrowsExactlyAsync<InvalidCommentInputException>(() => Service().CreateAsync(
            _userId, new("checkpoint", _targetId, content), default));
        _moderation.Verify(item => item.AnalyzeAsync(It.IsAny<CommentModerationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        _rateLimitStore.Verify(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: dự phòng kiểm duyệt. Arrange: mô hình kiểm duyệt quá thời gian.
    // Act: gửi bình luận. Assert: lưu trạng thái chờ và hoàn tất quota đã cấp.
    [TestMethod]
    [TestCategory("UT209-10")]
    public Task UT209_10_CreateAsync_ModerationTimeout_PersistsPendingComment() =>
        AssertModerationFailureAsync("timeout");

    // Chức năng: dự phòng kiểm duyệt. Arrange: dịch vụ kiểm duyệt trả lỗi HTTP.
    // Act: gửi bình luận. Assert: lưu trạng thái chờ và hoàn tất quota đã cấp.
    [TestMethod]
    [TestCategory("UT209-11")]
    public Task UT209_11_CreateAsync_ModerationHttpFailure_PersistsPendingComment() =>
        AssertModerationFailureAsync("http");

    // Chức năng: dự phòng kiểm duyệt. Arrange: phản hồi kiểm duyệt không đọc được JSON.
    // Act: gửi bình luận. Assert: lưu trạng thái chờ và hoàn tất quota đã cấp.
    [TestMethod]
    [TestCategory("UT209-12")]
    public Task UT209_12_CreateAsync_ModerationMalformedJson_PersistsPendingComment() =>
        AssertModerationFailureAsync("json");

    private async Task AssertModerationFailureAsync(string failure)
    {
        var reservation = Reservation();
        _rateLimitStore.Setup(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: reservation));
        Exception error = failure switch
        {
            "timeout" => new TaskCanceledException(),
            "http" => new HttpRequestException(),
            _ => new System.Text.Json.JsonException()
        };
        _moderation.Setup(item => item.AnalyzeAsync(It.IsAny<CommentModerationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(error);
        _repository.Setup(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommentData("Comment"));
        var request = new CreateCommentRequest("checkpoint", _targetId, "Comment");
        var service = Service();

        await service.CreateAsync(_userId, request, default);
        _repository.Verify(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), null, It.IsAny<CancellationToken>()), Times.Once);
        _rateLimitStore.Verify(item => item.ReleaseAsync(reservation, CancellationToken.None), Times.Never);
        _rateLimitStore.Verify(item => item.CompleteAsync(reservation, CancellationToken.None), Times.Once);
    }

    // Chức năng: lọc nội dung bình luận tại chỗ. Arrange: nội dung chứa URL đầy đủ.
    // Act: gửi bình luận. Assert: từ chối trước khi cấp reservation.
    [TestMethod]
    [TestCategory("UT209-13")]
    public Task UT209_13_CreateAsync_FullUrl_RejectsBeforeReservation() =>
        AssertLocalFilterRejectsAsync("Truy cập https://example.com ngay");

    // Chức năng: lọc nội dung bình luận tại chỗ. Arrange: nội dung chứa tên miền không có giao thức.
    // Act: gửi bình luận. Assert: từ chối trước khi cấp reservation.
    [TestMethod]
    [TestCategory("UT209-14")]
    public Task UT209_14_CreateAsync_BareDomain_RejectsBeforeReservation() =>
        AssertLocalFilterRejectsAsync("xem example.vn nhé");

    // Chức năng: lọc nội dung bình luận tại chỗ. Arrange: nội dung chứa từ ngữ bị cấm.
    // Act: gửi bình luận. Assert: từ chối trước khi cấp reservation.
    [TestMethod]
    [TestCategory("UT209-15")]
    public Task UT209_15_CreateAsync_Profanity_RejectsBeforeReservation() =>
        AssertLocalFilterRejectsAsync("địt mẹ");

    private async Task AssertLocalFilterRejectsAsync(string content)
    {
        await Assert.ThrowsExactlyAsync<InvalidCommentInputException>(() => Service().CreateAsync(
            _userId, new("checkpoint", _targetId, content), default));
        _rateLimitStore.Verify(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: tạo bình luận bị kiểm duyệt ẩn. Arrange: phân tích nội dung trả HIDE.
    // Act: tạo bình luận. Assert: giữ trạng thái hidden và không phát sự kiện realtime.
    [TestMethod]
    // Thiết kế nghiệm thu: UTD-12.02-08.
    [TestCategory("UT209-02")]
    public async Task UT209_02_CreateAsync_ModerationHidesContent_RetainsHiddenStatusWithoutRealtime()
    {
        var publisher = new Mock<SOS.BLL.Services.Interfaces.ICommentRealtimePublisher>();
        var analysis = new CommentModerationAnalysis(new(["SPAM"], "HIDE", 0.98m, "Quảng cáo"), "test", DateTime.UtcNow);
        _moderation.Setup(item => item.AnalyzeAsync(It.Is<CommentModerationRequest>(request => request.TargetType == "checkpoint"),
            It.IsAny<CancellationToken>())).ReturnsAsync(analysis);
        _rateLimitStore.Setup(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: Reservation()));
        _repository.Setup(item => item.CreateAsync(_userId, "checkpoint", _targetId, null, "Comment", It.IsAny<DateTime>(),
            analysis, It.IsAny<CancellationToken>())).ReturnsAsync(CommentData("Comment") with { Status = "hidden" });
        var service = new CommentService(_repository.Object, _rateLimitStore.Object, Options.Create(new CommentRateLimitOptions()),
            _moderation.Object, realtimePublisher: publisher.Object);

        var result = await service.CreateAsync(_userId, new("checkpoint", _targetId, "Comment"), default);
        Assert.AreEqual("hidden", result.Status);
        Assert.IsFalse(result.CanDelete);
        Assert.IsFalse(result.CanReport);
        publisher.Verify(item => item.PublishCreatedAsync(It.IsAny<SOS.BLL.DTOs.Comments.CommentCreatedRealtimeEvent>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: bảo vệ quota khi mất lease. Arrange: renew trả LeaseLost trước khi lưu bình luận.
    // Act: gửi bình luận. Assert: từ chối, không ghi dữ liệu và trả reservation.
    [TestMethod]
    [TestCategory("UT209-16")]
    public async Task UT209_16_CreateAsync_LeaseLostBeforeWrite_RejectsAndReleasesReservation()
    {
        var reservation = Reservation();
        _rateLimitStore.Setup(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: reservation));
        _rateLimitStore.Setup(item => item.RenewAsync(reservation, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome.LeaseLost));

        await Assert.ThrowsExactlyAsync<CommentRateLimitUnavailableException>(() =>
            Service().CreateAsync(_userId, new("checkpoint", _targetId, "Comment"), default));

        _repository.Verify(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(),
            It.IsAny<CancellationToken>()), Times.Never);
        _rateLimitStore.Verify(item => item.ReleaseAsync(reservation, CancellationToken.None), Times.Once);
        _rateLimitStore.Verify(item => item.CompleteAsync(reservation, It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: hoàn tất quota sau khi đã lưu bình luận. Arrange: Redis lỗi sau khi database commit.
    // Act: gửi bình luận. Assert: trả bản ghi đã lưu và đưa reservation vào hàng đợi đối soát.
    [TestMethod]
    [TestCategory("UT209-17")]
    public async Task UT209_17_CreateAsync_QuotaCompletionFails_QueuesReconciliationForPersistedComment()
    {
        var reservation = Reservation();
        var completionQueue = new Mock<ICommentRateLimitCompletionQueue>();
        _rateLimitStore.Setup(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: reservation));
        _repository.Setup(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommentData("Comment"));
        _rateLimitStore.Setup(item => item.CompleteAsync(reservation, CancellationToken.None))
            .ThrowsAsync(new IOException("Redis unavailable after database commit."));

        var created = await Service(completionQueue.Object)
            .CreateAsync(_userId, new("checkpoint", _targetId, "Comment"), default);

        Assert.AreEqual("Comment", created.Content);
        completionQueue.Verify(item => item.EnqueueAsync(reservation, CancellationToken.None), Times.Once);
        _rateLimitStore.Verify(item => item.ReleaseAsync(It.IsAny<CommentRateLimitReservation>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: gia hạn reservation trước khi ghi. Arrange: lần renew đầu tạm lỗi, lần sau thành công.
    // Act: gửi bình luận. Assert: thử lại đúng hai lần và chỉ ghi một bản ghi.
    [TestMethod]
    [TestCategory("UT209-18")]
    public async Task UT209_18_CreateAsync_RenewalTemporarilyFails_RetriesBeforePersisting()
    {
        var reservation = Reservation();
        _rateLimitStore.Setup(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: reservation));
        _rateLimitStore.SetupSequence(item => item.RenewAsync(reservation, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome.TemporarilyUnavailable))
            .ReturnsAsync(new CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome.Renewed));
        _repository.Setup(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommentData("Comment"));

        await Service().CreateAsync(_userId, new("checkpoint", _targetId, "Comment"), default);

        _rateLimitStore.Verify(item => item.RenewAsync(reservation, It.IsAny<CancellationToken>()), Times.Exactly(2));
        _repository.Verify(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // Chức năng: dừng tạo bình luận khi không thể gia hạn reservation. Arrange: cả hai lần renew đều tạm lỗi.
    // Act: gửi bình luận. Assert: từ chối, không ghi dữ liệu và trả reservation.
    [TestMethod]
    [TestCategory("UT209-19")]
    public async Task UT209_19_CreateAsync_RenewalRetriesExhausted_FailsBeforePersisting()
    {
        var reservation = Reservation();
        _rateLimitStore.Setup(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.Accepted, Reservation: reservation));
        _rateLimitStore.Setup(item => item.RenewAsync(reservation, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentRateLimitRenewalResult(CommentRateLimitRenewalOutcome.TemporarilyUnavailable));

        await Assert.ThrowsExactlyAsync<CommentRateLimitUnavailableException>(() =>
            Service().CreateAsync(_userId, new("checkpoint", _targetId, "Comment"), default));

        _rateLimitStore.Verify(item => item.RenewAsync(reservation, It.IsAny<CancellationToken>()), Times.Exactly(2));
        _repository.Verify(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(),
            It.IsAny<CancellationToken>()), Times.Never);
        _rateLimitStore.Verify(item => item.ReleaseAsync(reservation, CancellationToken.None), Times.Once);
    }

    private static CommentRateLimitReservation Reservation() =>
        new("user-key", "location-key", "duplicate-key", Guid.NewGuid().ToString("N"));

    private CommentData CommentData(string content) => new(
        Guid.NewGuid(),
        _userId,
        "Test User",
        null,
        "Customer",
        _targetId,
        null,
        null,
        null,
        content,
        "published",
        DateTime.UtcNow,
        DateTime.UtcNow,
        0);
}
