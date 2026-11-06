using Microsoft.Extensions.Options;
using Moq;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.Options;
using SOS.BLL.Services.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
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

    [TestInitialize]
    public void Initialize()
    {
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
                    request.CooldownSeconds == 10 &&
                    request.ShortTermLimit == 15 &&
                    request.DailyLimit == 60 &&
                    request.LocationLimit == 5 &&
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
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommentData("First comment"));

        var created = await Service().CreateAsync(
            _userId,
            new CreateCommentRequest("checkpoint", _targetId, "  First comment  "),
            default);

        Assert.AreEqual("First comment", created.Content);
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
            .ReturnsAsync(new CommentRateLimitResult(CommentRateLimitOutcome.RateLimited, 117));

        var exception = await Assert.ThrowsExactlyAsync<CommentRateLimitExceededException>(() =>
            Service().CreateAsync(
                _userId,
                new CreateCommentRequest("checkpoint", _targetId, "Another comment"),
                default));

        Assert.AreEqual(117, exception.RetryAfterSeconds);
        _repository.Verify(item => item.CreateAsync(
            It.IsAny<Guid>(),
            It.IsAny<string>(),
            It.IsAny<Guid>(),
            It.IsAny<Guid?>(),
            It.IsAny<string>(),
            It.IsAny<DateTime>(),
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
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database unavailable."));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().CreateAsync(
                _userId,
                new CreateCommentRequest("checkpoint", _targetId, "Comment"),
                default));

        _rateLimitStore.Verify(item => item.ReleaseAsync(reservation, CancellationToken.None), Times.Once);
    }

    private CommentService Service() => new(
        _repository.Object,
        _rateLimitStore.Object,
        Options.Create(new CommentRateLimitOptions()),
        TimeProvider.System);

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
