using Microsoft.Extensions.Logging.Abstractions;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;
using StackExchange.Redis;

namespace SOS.Tests.Integration;

[TestClass]
public sealed class CommentRateLimitRedisTests
{
    private ConnectionMultiplexer _connection = null!;
    private RedisCommentRateLimitStore _store = null!;
    private readonly List<Guid> _users = [];
    private IDatabase Database => _connection.GetDatabase();

    [TestInitialize]
    public async Task Initialize()
    {
        IntegrationTestEnvironment.EnsureRedis();
        var endpoint = Environment.GetEnvironmentVariable("SOS_COMMENT_TEST_REDIS");
        if (string.IsNullOrWhiteSpace(endpoint))
            Assert.Inconclusive("Set SOS_COMMENT_TEST_REDIS to an isolated localhost Redis endpoint.");
        var options = ConfigurationOptions.Parse(endpoint);
        Assert.IsTrue(options.EndPoints.All(item => item is System.Net.DnsEndPoint { Host: "localhost" or "127.0.0.1" }
            || item is System.Net.IPEndPoint ip && System.Net.IPAddress.IsLoopback(ip.Address)));
        _connection = await ConnectionMultiplexer.ConnectAsync(options);
        _store = new(_connection, NullLogger<RedisCommentRateLimitStore>.Instance);
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        if (_connection is null) return;
        // Delete only keys for random users created by this test; never flush the database.
        foreach (var endpoint in _connection.GetEndPoints())
        foreach (var user in _users)
        foreach (var key in _connection.GetServer(endpoint).Keys(pattern: $"sos:comment:v2:{{{user:N}}}:*"))
            await Database.KeyDeleteAsync(key);
        await _connection.DisposeAsync();
    }

    // Chức năng: giới hạn tần suất bình luận. Arrange: bình luận đầu được Redis ghi nhận với cooldown 10 giây.
    // Act: thử bình luận khác ngay, sau 3,1 giây, sau khoảng 9 giây và sau 10 giây.
    // Assert: các lần trước 10 giây bị từ chối; từ mốc 10 giây được nhận nếu chưa chạm quota khác.
    [TestMethod]
    [TestCategory("UT107-10")]
    public async Task UT107_10_CreateComment_BeforeTenSecondCooldown_BlocksUntilBoundary()
    {
        var request = Request() with { CooldownSeconds = 10, ShortTermLimit = 15, ShortTermWindowSeconds = 600 };
        var first = await _store.TryReserveAsync(request);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, first.Outcome);
        Assert.IsNotNull(first.Reservation);
        Assert.AreEqual(0L, await Database.SortedSetLengthAsync(first.Reservation.UserKey));
        Assert.AreEqual(CommentRateLimitCompletionOutcome.Completed,
            (await _store.CompleteAsync(first.Reservation)).Outcome);
        Assert.AreEqual(1L, await Database.SortedSetLengthAsync(first.Reservation.UserKey));
        var blocked = await _store.TryReserveAsync(request with { ContentHash = "second" });
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, blocked.Outcome);
        Assert.AreEqual(10, blocked.RetryAfterSeconds);
        await Task.Delay(3100);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(request with { ContentHash = "second" })).Outcome);
        await Task.Delay(6000);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(request with { ContentHash = "second" })).Outcome);
        await Task.Delay(1100);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await _store.TryReserveAsync(request with { ContentHash = "second" })).Outcome);
    }

    // Chức năng: áp dụng BR-307 trong Redis. Arrange: nạp các lượt thành công tại sát ngưỡng cho từng hạn mức độc lập.
    // Act: thử lượt kế tiếp trên checkpoint, tuyến và vùng nguy hiểm. Assert: từ chối tại 9 giây, lượt 16/10 phút,
    // lượt 61/24 giờ và lượt 6/đối tượng; nhận tại mốc 10 giây nếu chưa vượt hạn mức khác.
    [TestMethod]
    [TestCategory("UT107-08")]
    [TestCategory("BR307-01")]
    public async Task UT107_08_CreateComment_RedisQuotaBoundaries_EnforcesCooldownShortDailyAndTargetLimits()
    {
        CommentRateLimitRequest RuleRequest(string targetType = "checkpoint") => Request() with
        {
            TargetType = targetType, CooldownSeconds = 10, ShortTermLimit = 15,
            ShortTermWindowSeconds = 600, DailyLimit = 60, DailyWindowSeconds = 86400,
            PerTargetLimit = 5, PerTargetWindowSeconds = 600
        };
        string Prefix(CommentRateLimitRequest request) => $"sos:comment:v2:{{{request.UserId:N}}}";

        var cooldown = RuleRequest();
        await SeedQuota($"{Prefix(cooldown)}:success", 9);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(cooldown)).Outcome);
        await Database.KeyDeleteAsync($"{Prefix(cooldown)}:blocked");
        await SeedQuota($"{Prefix(cooldown)}:success", 11);
        var afterCooldown = await _store.TryReserveAsync(cooldown);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, afterCooldown.Outcome);
        await _store.ReleaseAsync(afterCooldown.Reservation!);

        var shortWindow = RuleRequest();
        await SeedQuota($"{Prefix(shortWindow)}:success", Enumerable.Range(20, 15).ToArray());
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(shortWindow)).Outcome);

        var daily = RuleRequest();
        await SeedQuota($"{Prefix(daily)}:daily", Enumerable.Range(3600, 60).ToArray());
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(daily)).Outcome);

        foreach (var type in new[] { "checkpoint", "dangerous_route", "danger_zone" })
        {
            var target = RuleRequest(type);
            await SeedQuota($"{Prefix(target)}:target:{type}:{target.TargetId:N}", 20, 21, 22, 23, 24);
            Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
                (await _store.TryReserveAsync(target)).Outcome, type);
            Assert.AreEqual(CommentRateLimitOutcome.Accepted,
                (await _store.TryReserveAsync(target with { TargetId = Guid.NewGuid() })).Outcome, type);
        }
    }

    [TestMethod]
    public async Task FiveSuccesses_UseBoundedDeadline_EarlyRetriesNeverExtendIt()
    {
        var request = Request();
        await SeedSuccesses(request, 12, 9, 6, 3, 0);
        var blocked = await _store.TryReserveAsync(request);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, blocked.Outcome);
        Assert.AreEqual(30, blocked.RetryAfterSeconds);
        var key = $"sos:comment:v2:{{{request.UserId:N}}}:blocked";
        var originalDeadline = await Database.KeyExpireTimeAsync(key);
        await Task.Delay(1100);
        var retries = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => _store.TryReserveAsync(request)));
        Assert.IsTrue(retries.All(result => result.Outcome == CommentRateLimitOutcome.RateLimited && result.RetryAfterSeconds <= 29));
        Assert.AreEqual(originalDeadline, await Database.KeyExpireTimeAsync(key));
        var ttl = await Database.KeyTimeToLiveAsync(key);
        Assert.IsNotNull(ttl);
        Assert.AreEqual((int)Math.Ceiling(ttl.Value.TotalSeconds), retries[^1].RetryAfterSeconds);
    }

    [TestMethod]
    public async Task RetryCheckpoint_KeepsQuotaUntilRollingWindowExpires()
    {
        var request = Request();
        await SeedSuccesses(request, 12, 9, 6, 3, 0);
        Assert.AreEqual(30, (await _store.TryReserveAsync(request)).RetryAfterSeconds);
        // Simulate reaching a checkpoint without spending 30 seconds in the test.
        await Database.KeyExpireAsync($"sos:comment:v2:{{{request.UserId:N}}}:blocked", TimeSpan.FromMilliseconds(1));
        await Task.Delay(20);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, (await _store.TryReserveAsync(request)).Outcome);
        await Database.KeyDeleteAsync($"sos:comment:v2:{{{request.UserId:N}}}:blocked");
        await SeedSuccesses(request, 61, 58, 55, 52, 49);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, (await _store.TryReserveAsync(request)).Outcome);
    }

    [TestMethod]
    public async Task RemainingWindowLessThanThirty_ReturnsActualRemainingSeconds()
    {
        var request = Request();
        await SeedSuccesses(request, 55, 52, 49, 46, 43);
        var blocked = await _store.TryReserveAsync(request);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, blocked.Outcome);
        Assert.IsTrue(blocked.RetryAfterSeconds is >= 4 and <= 5);
    }

    [TestMethod]
    public async Task ConcurrentInstances_OnlyOneUserReservationCanProceed()
    {
        var request = Request();
        using var otherConnection = await ConnectionMultiplexer.ConnectAsync(_connection.Configuration);
        var otherStore = new RedisCommentRateLimitStore(otherConnection, NullLogger<RedisCommentRateLimitStore>.Instance);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 50).Select(index =>
            (index % 2 == 0 ? _store : otherStore).TryReserveAsync(request with { ContentHash = index.ToString() })));
        Assert.AreEqual(1, attempts.Count(result => result.Outcome == CommentRateLimitOutcome.Accepted));
        Assert.AreEqual(49, attempts.Count(result => result.Outcome == CommentRateLimitOutcome.RateLimited));
        var reservation = attempts.Single(result => result.Reservation is not null).Reservation!;
        await _store.CompleteAsync(reservation);
        Assert.AreEqual(1L, await Database.SortedSetLengthAsync(reservation.UserKey));
    }

    [TestMethod]
    public async Task DifferentUsersAndTargets_HaveCorrectIsolation()
    {
        var first = Request();
        var other = Request();
        var reservation = (await _store.TryReserveAsync(first)).Reservation!;
        await _store.CompleteAsync(reservation);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, (await _store.TryReserveAsync(other)).Outcome);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(first with { TargetId = Guid.NewGuid() })).Outcome);
    }

    [TestMethod]
    public async Task FailedOperation_ReleaseDoesNotConsumeQuotaOrDuplicateKey()
    {
        var request = Request();
        var reservation = (await _store.TryReserveAsync(request)).Reservation!;
        await _store.ReleaseAsync(reservation);
        Assert.AreEqual(0L, await Database.SortedSetLengthAsync(reservation.UserKey));
        Assert.IsFalse(await Database.KeyExistsAsync(reservation.DuplicateKey));
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, (await _store.TryReserveAsync(request)).Outcome);
    }

    [TestMethod]
    public async Task Renewal_ProtectsSlowModeration_StaleOwnerCannotReleaseNewReservation()
    {
        var request = Request();
        var reservation = (await _store.TryReserveAsync(request)).Reservation!;
        await Database.KeyExpireAsync(reservation.PendingKey, TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(CommentRateLimitRenewalOutcome.Renewed, (await _store.RenewAsync(reservation)).Outcome);
        Assert.IsTrue((await Database.KeyTimeToLiveAsync(reservation.PendingKey)) > TimeSpan.FromSeconds(25));
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited, (await _store.TryReserveAsync(request)).Outcome);
        await _store.ReleaseAsync(reservation);
        var next = (await _store.TryReserveAsync(request)).Reservation!;
        await _store.ReleaseAsync(reservation);
        Assert.AreEqual(CommentRateLimitRenewalOutcome.LeaseLost, (await _store.RenewAsync(reservation)).Outcome);
        Assert.AreEqual(CommentRateLimitRenewalOutcome.Renewed, (await _store.RenewAsync(next)).Outcome);
    }

    [TestMethod]
    public async Task SuccessfulDuplicate_RemainsProtectedWithoutChangingCommentStatus()
    {
        var request = Request();
        var reservation = (await _store.TryReserveAsync(request)).Reservation!;
        await _store.CompleteAsync(reservation);
        await SeedSuccesses(request, 4);
        Assert.AreEqual(CommentRateLimitOutcome.Duplicate, (await _store.TryReserveAsync(request)).Outcome);
    }

    [TestMethod]
    public async Task Completion_IsIdempotentAndDoesNotIncreaseQuotaTwice()
    {
        var request = Request();
        var reservation = (await _store.TryReserveAsync(request)).Reservation!;

        Assert.AreEqual(CommentRateLimitCompletionOutcome.Completed,
            (await _store.CompleteAsync(reservation)).Outcome);
        Assert.AreEqual(CommentRateLimitCompletionOutcome.AlreadyCompleted,
            (await _store.CompleteAsync(reservation)).Outcome);
        Assert.AreEqual(1L, await Database.SortedSetLengthAsync(reservation.UserKey));
    }

    [TestMethod]
    public async Task LateCompletionRetry_UsesDuplicateMarkerAfterQuotaEntryExpires()
    {
        var reservation = (await _store.TryReserveAsync(Request())).Reservation!;
        Assert.AreEqual(CommentRateLimitCompletionOutcome.Completed,
            (await _store.CompleteAsync(reservation)).Outcome);
        await Database.KeyDeleteAsync(reservation.UserKey);

        Assert.AreEqual(CommentRateLimitCompletionOutcome.AlreadyCompleted,
            (await _store.CompleteAsync(reservation)).Outcome);
        Assert.AreEqual(0L, await Database.SortedSetLengthAsync(reservation.UserKey));
    }

    [TestMethod]
    public async Task DelayedCompletion_InvalidatesReservationGrantedAgainstStaleQuota()
    {
        var request = Request();
        var committedReservation = (await _store.TryReserveAsync(request)).Reservation!;
        await Database.KeyDeleteAsync(committedReservation.PendingKey);
        var conflictingReservation = (await _store.TryReserveAsync(request with { ContentHash = "next" })).Reservation!;

        Assert.AreEqual(CommentRateLimitCompletionOutcome.Completed,
            (await _store.CompleteAsync(committedReservation)).Outcome);

        Assert.AreEqual(CommentRateLimitRenewalOutcome.LeaseLost,
            (await _store.RenewAsync(conflictingReservation)).Outcome);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await _store.TryReserveAsync(request with { ContentHash = "retry" })).Outcome);
        Assert.AreEqual(1L, await Database.SortedSetLengthAsync(committedReservation.UserKey));
    }

    [TestMethod]
    public async Task ConcurrentCompletion_RecordsOneQuotaEntry()
    {
        var reservation = (await _store.TryReserveAsync(Request())).Reservation!;

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => _store.CompleteAsync(reservation)));

        Assert.AreEqual(1, results.Count(result => result.Outcome == CommentRateLimitCompletionOutcome.Completed));
        Assert.AreEqual(19, results.Count(result => result.Outcome == CommentRateLimitCompletionOutcome.AlreadyCompleted));
        Assert.AreEqual(1L, await Database.SortedSetLengthAsync(reservation.UserKey));
    }

    [TestMethod]
    public async Task ConnectionDrop_MultiplexerReconnectsAndStoreAcceptsNewReservation()
    {
        var restored = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _connection.ConnectionRestored += (_, _) => restored.TrySetResult();
        var clientId = (long)await Database.ExecuteAsync("CLIENT", "ID");
        var adminOptions = ConfigurationOptions.Parse(_connection.Configuration);
        adminOptions.AllowAdmin = true;
        await using var admin = await ConnectionMultiplexer.ConnectAsync(adminOptions);

        await admin.GetServer(admin.GetEndPoints()[0]).ExecuteAsync("CLIENT", "KILL", "ID", clientId);
        await restored.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var result = await _store.TryReserveAsync(Request());
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, result.Outcome);
    }

    private CommentRateLimitRequest Request()
    {
        var user = Guid.NewGuid();
        _users.Add(user);
        return new(user, "checkpoint", Guid.NewGuid(), "test-hash", 3, 5, 60, 600, 30);
    }

    private async Task SeedSuccesses(CommentRateLimitRequest request, params int[] ages)
    {
        var clock = (RedisResult[])(await Database.ExecuteAsync("TIME"))!;
        var now = (long)clock[0] * 1000 + (long)clock[1] / 1000;
        var key = $"sos:comment:v2:{{{request.UserId:N}}}:success";
        await Database.KeyDeleteAsync(key);
        await Database.SortedSetAddAsync(key, ages.Select((age, index) =>
            new SortedSetEntry($"seed-{index}", now - age * 1000L)).ToArray());
    }

    private async Task SeedQuota(string key, params int[] ages)
    {
        var clock = (RedisResult[])(await Database.ExecuteAsync("TIME"))!;
        var now = (long)clock[0] * 1000 + (long)clock[1] / 1000;
        await Database.KeyDeleteAsync(key);
        await Database.SortedSetAddAsync(key, ages.Select((age, index) =>
            new SortedSetEntry($"seed-{index}", now - age * 1000L)).ToArray());
    }
}
