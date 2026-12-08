using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SOS.BLL.BackgroundJobs;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.Tests.BackgroundJobs;

[TestClass]
public sealed class CommentRateLimitCompletionWorkerTests
{
    // Chức năng: đối soát quota sau khi database đã lưu bình luận. Arrange: complete đầu tiên ném lỗi I/O.
    // Act: worker nhận reservation từ queue. Assert: thử lại cùng reservation đến khi xác nhận thành công.
    [TestMethod]
    [TestCategory("UT199-01")]
    public async Task UT199_01_CommentRateLimitCompletionWorker_FirstCompletionFails_RetriesSameReservation()
    {
        var queue = new CommentRateLimitCompletionQueue();
        var store = new Mock<ICommentRateLimitStore>();
        var reservation = new CommentRateLimitReservation(
            "user-key", "pending-key", "duplicate-key", Guid.NewGuid().ToString("N"));
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callCount = 0;
        store.Setup(item => item.CompleteAsync(reservation, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                if (callCount == 1) throw new IOException("test worker exception");
                recovered.TrySetResult();
                return Task.FromResult(
                    new CommentRateLimitCompletionResult(CommentRateLimitCompletionOutcome.Completed));
            });
        var worker = new CommentRateLimitCompletionWorker(
            queue,
            store.Object,
            Options.Create(new RedisOptions { CompletionRetryWindowSeconds = 30 }),
            NullLogger<CommentRateLimitCompletionWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await queue.EnqueueAsync(reservation);
            await recovered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
            worker.Dispose();
        }

        store.Verify(item => item.CompleteAsync(reservation, It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }
}
