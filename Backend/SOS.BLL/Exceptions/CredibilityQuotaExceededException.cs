using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Exceptions;

public sealed class CredibilityQuotaExceededException(CredibilityAccessDecision decision)
    : Exception(decision.Message)
{
    public CredibilityAccessDecision Decision { get; } = decision;
    public int RetryAfterSeconds => Decision.ResetAt is { } resetAt
        ? Math.Max(1, (int)Math.Ceiling((resetAt - DateTime.UtcNow).TotalSeconds))
        : 60;
}
