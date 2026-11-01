namespace SOS.BLL.Exceptions;

public sealed class EvidenceRateLimitException(int retryAfterSeconds)
    : Exception("Evidence creation limit reached. Please try again later.")
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}
