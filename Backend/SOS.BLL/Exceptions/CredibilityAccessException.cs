using SOS.BLL.DTOs.Credibility;

namespace SOS.BLL.Exceptions;

public sealed class CredibilityAccessException(
    string code,
    CredibilityAccessDecision decision) : Exception(decision.Message)
{
    public string Code { get; } = code;
    public CredibilityAccessDecision Decision { get; } = decision;
}
