namespace SOS.BLL.Exceptions;

public sealed class AuthRateLimitException(int retryAfterSeconds)
    : Exception("Too many attempts. Please wait before trying again.")
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}
