namespace SOS.BLL.Exceptions;

public sealed class CommentRateLimitExceededException(int retryAfterSeconds)
    : Exception($"You are posting comments too quickly. Please try again in {Math.Max(1, retryAfterSeconds)} {(retryAfterSeconds <= 1 ? "second" : "seconds")}.")
{
    public int RetryAfterSeconds { get; } = Math.Max(1, retryAfterSeconds);
}
