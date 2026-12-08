using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;
using StackExchange.Redis;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class FallbackCommentRateLimitStoreTests
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public void Advance(int seconds) => Now = Now.AddSeconds(seconds);
    }

    // Chức năng: chọn store quota bình luận. Arrange: Redis trả Accepted.
    // Act: đặt chỗ. Assert: dùng reservation Redis và không chuyển sang bộ nhớ.
    [TestMethod]
    [TestCategory("UT356-01")]
    public async Task UT356_01_FallbackCommentRateLimitStore_RedisAvailable_UsesRedisReservation()
    {
        var database = new Mock<IDatabase>();
        database.Setup(item => item.ScriptEvaluateAsync(It.IsAny<string>(), It.IsAny<RedisKey[]>(),
                It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisResult.Create([(RedisValue)0L, (RedisValue)0L]));
        var connection = new Mock<IConnectionMultiplexer>();
        connection.Setup(item => item.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(database.Object);
        var redis = new RedisCommentRateLimitStore(connection.Object,
            NullLogger<RedisCommentRateLimitStore>.Instance);
        var clock = new TestClock();
        var store = new FallbackCommentRateLimitStore(redis, new InMemoryCommentRateLimitStore(clock),
            clock, NullLogger<FallbackCommentRateLimitStore>.Instance);
        var request = new CommentRateLimitRequest(Guid.NewGuid(), "checkpoint", Guid.NewGuid(),
            "hash", 3, 5, 60, 600, 30);

        var result = await store.TryReserveAsync(request);

        Assert.AreEqual(CommentRateLimitOutcome.Accepted, result.Outcome);
        StringAssert.StartsWith(result.Reservation!.UserKey, "sos:comment:v2:");
        database.Verify(item => item.ScriptEvaluateAsync(RedisCommentRateLimitStore.ReserveScript,
            It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Once);
    }

    // Chức năng: dự phòng quota khi Redis lỗi. Arrange: Redis ngắt kết nối và đồng hồ giả.
    // Act: gửi bình luận qua nhiều mốc. Assert: cooldown, quota, chống trùng và cửa sổ dự phòng được giữ nguyên.
    [TestMethod]
    [TestCategory("UT356-02")]
    public async Task UT356_02_FallbackCommentRateLimitStore_RedisUnavailable_PreservesRulesInMemory()
    {
        var clock = new TestClock();
        var database = new Mock<IDatabase>();
        database.Setup(item => item.ScriptEvaluateAsync(It.IsAny<string>(), It.IsAny<RedisKey[]>(),
                It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "offline"));
        var connection = new Mock<IConnectionMultiplexer>();
        connection.Setup(item => item.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(database.Object);
        var redis = new RedisCommentRateLimitStore(connection.Object,
            NullLogger<RedisCommentRateLimitStore>.Instance,
            Options.Create(new RedisOptions { TransientRetryCount = 0 }));
        var store = new FallbackCommentRateLimitStore(redis, new InMemoryCommentRateLimitStore(clock),
            clock, NullLogger<FallbackCommentRateLimitStore>.Instance);
        var user = Guid.NewGuid();
        var target = Guid.NewGuid();
        CommentRateLimitRequest Request(int number) => new(user, "checkpoint", target,
            $"hash-{number}", 3, 5, 60, 600, 30, PerTargetLimit: 10);

        var first = await store.TryReserveAsync(Request(0));
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, first.Outcome);
        Assert.IsNotNull(first.Reservation);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, (await store.TryReserveAsync(Request(1))).Outcome);
        await store.ReleaseAsync(first.Reservation);
        var released = await store.TryReserveAsync(Request(0));
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, released.Outcome);
        await store.CompleteAsync(released.Reservation!);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, (await store.TryReserveAsync(Request(1))).Outcome);
        clock.Advance(3);
        Assert.AreEqual(CommentRateLimitOutcome.Duplicate, (await store.TryReserveAsync(Request(0))).Outcome);

        for (var i = 1; i < 5; i++)
        {
            var accepted = await store.TryReserveAsync(Request(i));
            Assert.AreEqual(CommentRateLimitOutcome.Accepted, accepted.Outcome);
            await store.CompleteAsync(accepted.Reservation!);
            clock.Advance(3);
        }
        var quota = await store.TryReserveAsync(Request(5));
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, quota.Outcome);
        Assert.AreEqual(30, quota.RetryAfterSeconds);
        clock.Advance(46);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, (await store.TryReserveAsync(Request(5))).Outcome);
        // Người dùng vẫn ở store dự phòng trong cửa sổ quota dài nhất là 24 giờ.
        database.Verify(item => item.ScriptEvaluateAsync(It.IsAny<string>(), It.IsAny<RedisKey[]>(),
            It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Once);
        clock.Advance(601);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, (await store.TryReserveAsync(Request(6))).Outcome);
        database.Verify(item => item.ScriptEvaluateAsync(It.IsAny<string>(), It.IsAny<RedisKey[]>(),
            It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Once);
    }

    // Chức năng: hoàn tất quota trong bộ nhớ. Arrange: reservation đã được commit.
    // Act: hoàn tất lại và xóa marker trùng. Assert: không đếm hai lần; sau cooldown có thể đặt chỗ mới.
    [TestMethod]
    [TestCategory("UT356-03")]
    public async Task UT356_03_FallbackCommentRateLimitStore_RepeatedCompletion_RemainsIdempotent()
    {
        var clock = new TestClock();
        var store = new InMemoryCommentRateLimitStore(clock);
        var request = new CommentRateLimitRequest(Guid.NewGuid(), "checkpoint", Guid.NewGuid(),
            "hash", 3, 5, 60, 600, 30);
        var reservation = (await store.TryReserveAsync(request)).Reservation!;
        Assert.AreEqual(CommentRateLimitCompletionOutcome.Completed,
            (await store.CompleteAsync(reservation)).Outcome);
        Assert.AreEqual(CommentRateLimitCompletionOutcome.AlreadyCompleted,
            (await store.CompleteAsync(reservation)).Outcome);
        await store.RemoveDuplicateAsync(request.UserId, request.TargetType, request.TargetId, request.ContentHash);
        Assert.AreEqual(CommentRateLimitCompletionOutcome.AlreadyCompleted,
            (await store.CompleteAsync(reservation)).Outcome);
        clock.Advance(3);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, (await store.TryReserveAsync(request)).Outcome);
    }
}
