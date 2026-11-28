namespace SOS.BLL.Exceptions;

public sealed class MapSubmissionLimitException(
    string message,
    int? retryAfterSeconds = null) : Exception(message)
{
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
}
