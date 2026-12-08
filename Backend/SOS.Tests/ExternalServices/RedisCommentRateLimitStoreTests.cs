using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;
using StackExchange.Redis;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class RedisCommentRateLimitStoreTests
{
    private readonly Mock<IConnectionMultiplexer> _connection = new();
    private readonly Mock<IDatabase> _database = new();

    [TestInitialize]
    public void Initialize()
    {
        _connection.Setup(item => item.GetDatabase(It.IsAny<int>(), It.IsAny<object>()))
            .Returns(_database.Object);
        _connection.SetupGet(item => item.IsConnected).Returns(false);
    }

    // Chức năng: đặt chỗ quota bình luận trên Redis. Arrange: script hết thời gian ở cả hai lần gọi.
    // Act: đặt chỗ. Assert: thử lại một lần rồi báo Unavailable, không cấp quota giả.
    [TestMethod]
    [TestCategory("UT358-01")]
    public async Task UT358_01_RedisCommentRateLimitStore_RedisTimeout_RetriesThenReportsUnavailable()
    {
        _database.Setup(item => item.ScriptEvaluateAsync(
                It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisTimeoutException("test timeout", CommandStatus.Sent));
        var store = Store();

        var result = await store.TryReserveAsync(Request());

        Assert.AreEqual(CommentRateLimitOutcome.Unavailable, result.Outcome);
        _database.Verify(item => item.ScriptEvaluateAsync(
            RedisCommentRateLimitStore.ReserveScript,
            It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Exactly(2));
    }

    // Chức năng: đặt chỗ quota sau timeout không rõ kết quả. Arrange: lần đầu timeout, lần sau Redis trả Accepted.
    // Act: thử lại. Assert: giữ nguyên reservation ID và dùng namespace môi trường.
    [TestMethod]
    [TestCategory("UT358-02")]
    public async Task UT358_02_RedisCommentRateLimitStore_AmbiguousTimeout_ReusesReservationId()
    {
        var calls = new List<(RedisKey[] Keys, RedisValue[] Values)>();
        _database.Setup(item => item.ScriptEvaluateAsync(
                It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .Returns((string _, RedisKey[] keys, RedisValue[] values, CommandFlags _) =>
            {
                calls.Add((keys, values));
                if (calls.Count == 1)
                    throw new RedisTimeoutException("test ambiguous timeout", CommandStatus.Sent);
                return Task.FromResult(RedisResult.Create([(RedisValue)0L, (RedisValue)0L]));
            });

        var result = await Store().TryReserveAsync(Request());

        Assert.AreEqual(CommentRateLimitOutcome.Accepted, result.Outcome);
        Assert.HasCount(2, calls);
        Assert.AreEqual(calls[0].Values[0], calls[1].Values[0]);
        StringAssert.StartsWith(result.Reservation!.UserKey, "sos:test:comment:v2:");
    }

    // Chức năng: gia hạn reservation. Arrange: kết nối Redis bị ngắt.
    // Act: gọi renew. Assert: báo tạm không khả dụng, không kết luận sai rằng lease đã mất.
    [TestMethod]
    [TestCategory("UT358-03")]
    public async Task UT358_03_RedisCommentRateLimitStore_ConnectionFails_ReportsTemporaryUnavailable()
    {
        _database.Setup(item => item.ScriptEvaluateAsync(
                It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "test connection failure"));

        var result = await Store().RenewAsync(Reservation());

        Assert.AreEqual(CommentRateLimitRenewalOutcome.TemporarilyUnavailable, result.Outcome);
        _database.Verify(item => item.ScriptEvaluateAsync(
            RedisCommentRateLimitStore.RenewScript,
            It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Once);
    }

    // Chức năng: hoàn tất quota sau khi lưu bình luận. Arrange: Redis trả lỗi I/O ở cả hai lần gọi.
    // Act: gửi complete với cùng reservation. Assert: thử lại cùng ID và báo chưa xác nhận.
    [TestMethod]
    [TestCategory("UT358-04")]
    public async Task UT358_04_RedisCommentRateLimitStore_AmbiguousIoFailure_RetriesWithoutConfirming()
    {
        _database.Setup(item => item.ScriptEvaluateAsync(
                It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new IOException("test ambiguous completion"));
        var reservation = Reservation();

        var result = await Store().CompleteAsync(reservation);

        Assert.AreEqual(CommentRateLimitCompletionOutcome.TemporarilyUnavailable, result.Outcome);
        _database.Verify(item => item.ScriptEvaluateAsync(
            RedisCommentRateLimitStore.CompleteScript,
            It.IsAny<RedisKey[]>(),
            It.Is<RedisValue[]>(values => values[0].ToString() == reservation.ReservationId),
            It.IsAny<CommandFlags>()), Times.Exactly(2));
    }

    // Chức năng: trả reservation khi thao tác bình luận thất bại. Arrange: Redis trả lỗi I/O hai lần.
    // Act: gọi release. Assert: thử lại một lần và để lease tự hết hạn nếu vẫn lỗi.
    [TestMethod]
    [TestCategory("UT358-05")]
    public async Task UT358_05_RedisCommentRateLimitStore_TransientFailure_RetriesBeforeLeaseExpiry()
    {
        _database.Setup(item => item.ScriptEvaluateAsync(
                It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new IOException("test release failure"));

        await Store().ReleaseAsync(Reservation());

        _database.Verify(item => item.ScriptEvaluateAsync(
            RedisCommentRateLimitStore.ReleaseScript,
            It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()), Times.Exactly(2));
    }

    private RedisCommentRateLimitStore Store() => new(
        _connection.Object,
        NullLogger<RedisCommentRateLimitStore>.Instance,
        Options.Create(new RedisOptions
        {
            InstanceName = "sos:test",
            TransientRetryCount = 1,
            TransientRetryDelayMilliseconds = 50
        }));

    private static CommentRateLimitRequest Request() => new(
        Guid.NewGuid(), "checkpoint", Guid.NewGuid(), "hash", 3, 5, 60, 600, 30);

    private static CommentRateLimitReservation Reservation() => new(
        "user-key", "pending-key", "duplicate-key", Guid.NewGuid().ToString("N"));
}
