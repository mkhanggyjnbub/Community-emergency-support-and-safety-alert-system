using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.Tests.ExternalServices;

[TestClass]
public sealed class CommentRateLimitBoundaryTests
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
        public void Advance(int seconds) => Now = Now.AddSeconds(seconds);
    }

    private static CommentRateLimitRequest Request(Guid user, Guid target, int index) =>
        new(user, "checkpoint", target, $"content-{index}", 10, 15, 600, 600, 30,
            DailyLimit: 60, DailyWindowSeconds: 86400, PerTargetLimit: 5, PerTargetWindowSeconds: 600);

    private static async Task CommitAsync(InMemoryCommentRateLimitStore store, CommentRateLimitRequest request)
    {
        var result = await store.TryReserveAsync(request);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted, result.Outcome);
        Assert.IsNotNull(result.Reservation);
        Assert.AreEqual(CommentRateLimitCompletionOutcome.Completed,
            (await store.CompleteAsync(result.Reservation)).Outcome);
    }

    // Chức năng: giới hạn thời gian giữa hai bình luận. Arrange: tác giả vừa gửi thành công một bình luận.
    // Act: thử nội dung khác ở giây thứ 9 và giây thứ 10. Assert: từ chối trước 10 giây, nhận tại ranh giới.
    [TestMethod]
    [TestCategory("UT357-01")]
    public async Task UT357_01_InMemoryCommentRateLimitStore_SecondRequestBeforeTenSeconds_BlocksUntilBoundary()
    {
        var clock = new TestClock();
        var store = new InMemoryCommentRateLimitStore(clock);
        var user = Guid.NewGuid();
        var target = Guid.NewGuid();
        await CommitAsync(store, Request(user, target, 1));
        clock.Advance(9);
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await store.TryReserveAsync(Request(user, target, 2))).Outcome);
        clock.Advance(1);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await store.TryReserveAsync(Request(user, target, 2))).Outcome);
    }

    // Chức năng: giới hạn số bình luận trong 10 phút. Arrange: cùng tác giả gửi 15 nội dung khác nhau trên 15 đối tượng.
    // Act: gửi lượt thứ 16 sau cooldown rồi thử lại khi hết 600 giây. Assert: từ chối lượt vượt ngưỡng và nhận lại ở ranh giới.
    [TestMethod]
    [TestCategory("UT357-02")]
    public async Task UT357_02_InMemoryCommentRateLimitStore_SixteenthRequestWithinTenMinutes_RejectsExcess()
    {
        var clock = new TestClock();
        var store = new InMemoryCommentRateLimitStore(clock);
        var user = Guid.NewGuid();
        for (var index = 0; index < 15; index++)
        {
            await CommitAsync(store, Request(user, Guid.NewGuid(), index));
            clock.Advance(10);
        }
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await store.TryReserveAsync(Request(user, Guid.NewGuid(), 16))).Outcome);
        clock.Advance(450);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await store.TryReserveAsync(Request(user, Guid.NewGuid(), 17))).Outcome);
    }

    // Chức năng: giới hạn số bình luận trong 24 giờ liên tục. Arrange: cùng tác giả gửi 60 lượt cách nhau 600 giây.
    // Act: gửi lượt thứ 61 rồi thử lại khi hết 86.400 giây. Assert: hạn mức ngày từ chối trước hạn và nhận tại ranh giới.
    [TestMethod]
    [TestCategory("UT357-03")]
    public async Task UT357_03_InMemoryCommentRateLimitStore_SixtyFirstRequestWithinDay_RejectsExcess()
    {
        var clock = new TestClock();
        var store = new InMemoryCommentRateLimitStore(clock);
        var user = Guid.NewGuid();
        for (var index = 0; index < 60; index++)
        {
            await CommitAsync(store, Request(user, Guid.NewGuid(), index));
            clock.Advance(600);
        }
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await store.TryReserveAsync(Request(user, Guid.NewGuid(), 61))).Outcome);
        clock.Advance(50400);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await store.TryReserveAsync(Request(user, Guid.NewGuid(), 62))).Outcome);
    }

    // Chức năng: giới hạn bình luận theo đối tượng. Arrange: một tác giả gửi năm nội dung khác nhau đến cùng checkpoint.
    // Act: gửi lượt thứ sáu, thử đối tượng khác rồi thử lại khi hết 600 giây. Assert: chỉ đối tượng cũ bị chặn trong cửa sổ.
    [TestMethod]
    [TestCategory("UT357-04")]
    public async Task UT357_04_InMemoryCommentRateLimitStore_SixthRequestOnOneTarget_RejectsExcess()
    {
        var clock = new TestClock();
        var store = new InMemoryCommentRateLimitStore(clock);
        var user = Guid.NewGuid();
        var target = Guid.NewGuid();
        for (var index = 0; index < 5; index++)
        {
            await CommitAsync(store, Request(user, target, index));
            clock.Advance(10);
        }
        Assert.AreEqual(CommentRateLimitOutcome.RateLimited,
            (await store.TryReserveAsync(Request(user, target, 6))).Outcome);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await store.TryReserveAsync(Request(user, Guid.NewGuid(), 7))).Outcome);
        clock.Advance(550);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await store.TryReserveAsync(Request(user, target, 8))).Outcome);
    }

    // Chức năng: chống gửi lặp nội dung. Arrange: một bình luận đã được lưu và cooldown 10 giây đã hết.
    // Act: gửi lại nội dung cũ trước và tại mốc 600 giây. Assert: từ chối khi trùng và nhận lại khi marker hết hạn.
    [TestMethod]
    [TestCategory("UT357-05")]
    public async Task UT357_05_InMemoryCommentRateLimitStore_SameContentWithinTenMinutes_RejectsDuplicate()
    {
        var clock = new TestClock();
        var store = new InMemoryCommentRateLimitStore(clock);
        var request = Request(Guid.NewGuid(), Guid.NewGuid(), 1);
        await CommitAsync(store, request);
        clock.Advance(10);
        var replay = await store.TryReserveAsync(request);
        Assert.AreEqual(CommentRateLimitOutcome.Duplicate, replay.Outcome);
        Assert.IsNull(replay.Reservation);
        clock.Advance(590);
        Assert.AreEqual(CommentRateLimitOutcome.Accepted,
            (await store.TryReserveAsync(request)).Outcome);
    }
}
