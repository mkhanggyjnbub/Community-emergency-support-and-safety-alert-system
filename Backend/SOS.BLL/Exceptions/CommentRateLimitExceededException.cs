namespace SOS.BLL.Exceptions;

public sealed class CommentRateLimitExceededException(int retryAfterSeconds)
    : Exception("You have commented too much. Please try again later.")
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}
