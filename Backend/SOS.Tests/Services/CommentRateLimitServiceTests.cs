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

    [TestMethod]
    public async Task CreateAsync_FirstComment_ReservesAndCreatesComment()
    {
        var reservation = Reservation();
        _rateLimitStore
            .Setup(item => item.TryReserveAsync(
                It.Is<CommentRateLimitRequest>(request =>
                    request.UserId == _userId &&
                    request.TargetId == _targetId &&
                    request.CooldownSeconds == 3 &&
                    request.ShortTermLimit == 5 &&
                    request.ShortTermWindowSeconds == 60 &&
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
        Assert.AreEqual(3, created.CooldownSeconds);
        _rateLimitStore.Verify(item => item.CompleteAsync(reservation, CancellationToken.None), Times.Once);
        _rateLimitStore.Verify(item => item.ReleaseAsync(
            It.IsAny<CommentRateLimitReservation>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAsync_RateLimited_UsesStoreRetryAfter()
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

    [TestMethod]
    public async Task CreateAsync_UnicodeAndWhitespaceDuplicate_IsRejected()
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

    [TestMethod]
    public async Task CreateAsync_RedisUnavailable_FailsClosed()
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

    [TestMethod]
    public async Task CreateAsync_DatabaseFailure_ReleasesReservation()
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

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("\t\r\n")]
    public async Task CreateAsync_EmptyContent_NeverCallsModeration(string content)
    {
        await Assert.ThrowsExactlyAsync<InvalidCommentInputException>(() => Service().CreateAsync(
            _userId, new("checkpoint", _targetId, content), default));
        _moderation.Verify(item => item.AnalyzeAsync(It.IsAny<CommentModerationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        _rateLimitStore.Verify(item => item.TryReserveAsync(It.IsAny<CommentRateLimitRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("timeout")]
    [DataRow("http")]
    [DataRow("json")]
    public async Task CreateAsync_ModerationFailure_ReleasesReservationAndRetryCreatesOnce(string failure)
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
        _moderation.SetupSequence(item => item.AnalyzeAsync(It.IsAny<CommentModerationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(error)
            .ReturnsAsync(new CommentModerationAnalysis(new([], "ALLOW", 0.9m, "Phù hợp"), "test", DateTime.UtcNow));
        _repository.Setup(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommentData("Comment"));
        var request = new CreateCommentRequest("checkpoint", _targetId, "Comment");
        var service = Service();

        await Assert.ThrowsExactlyAsync<CommentModerationUnavailableException>(() => service.CreateAsync(_userId, request, default));
        _repository.Verify(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(), It.IsAny<CancellationToken>()), Times.Never);
        _rateLimitStore.Verify(item => item.ReleaseAsync(reservation, CancellationToken.None), Times.Once);

        _rateLimitStore.Verify(item => item.CompleteAsync(It.IsAny<CommentRateLimitReservation>(), It.IsAny<CancellationToken>()), Times.Never);

        await service.CreateAsync(_userId, request, default);
        _rateLimitStore.Verify(item => item.CompleteAsync(reservation, CancellationToken.None), Times.Once);
        _repository.Verify(item => item.CreateAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(),
            It.IsAny<Guid?>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<CommentModerationAnalysis>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task CreateAsync_HiddenComment_DoesNotPublishRealtime()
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

    [TestMethod]
    public async Task CreateAsync_LeaseLostBeforePersistence_FailsClosedAndReleasesReservation()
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

    [TestMethod]
    public async Task CreateAsync_CompletionFailure_QueuesReconciliationAndReturnsPersistedComment()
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

    [TestMethod]
    public async Task CreateAsync_TemporaryRenewalFailure_RetriesBeforePersistence()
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

    [TestMethod]
    public async Task CreateAsync_TemporaryRenewalFailureExhausted_FailsClosedBeforePersistence()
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
