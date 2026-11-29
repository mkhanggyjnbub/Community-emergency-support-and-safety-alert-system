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

    [TestMethod]
    public async Task RedisAvailable_UsesRedisReservation()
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

    [TestMethod]
    public async Task RedisUnavailable_UsesMemoryAndRetainsCooldownQuotaAndDuplicateRules()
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
            $"hash-{number}", 3, 5, 60, 600, 30);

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
        // The user stays on the fallback while its duplicate window is active.
        database.Verify(item => item.ScriptEvaluateAsync(It.IsAny<string>(), It.IsAny<RedisKey[]>(),
            It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Once);
    }

    [TestMethod]
    public async Task MemoryCompletion_IsIdempotentAndDeletionClearsOnlyDuplicateMarker()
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
