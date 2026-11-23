namespace SOS.BLL.DTOs.Credibility;

public sealed record CredibilityAccessLease(
    CredibilityAccessDecision Decision,
    string? RequestId,
    bool UsageReserved);
