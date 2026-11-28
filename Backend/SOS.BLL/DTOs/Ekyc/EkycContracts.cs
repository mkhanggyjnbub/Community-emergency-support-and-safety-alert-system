namespace SOS.BLL.DTOs.Ekyc;
public sealed record CreateEkycSession(Guid ClientRequestId, bool Consent, string ConsentVersion, string? ExpectedProvider = null);
public sealed record EkycStepResponse(string Name, string Status, string? ErrorCode);
public sealed record EkycSessionResponse(Guid VerificationId, string Provider, string ProcessingState, string CheckOutcome,
    string DecisionState, bool IsVerified, IReadOnlyList<EkycStepResponse> Steps,
    DateTime CreatedAt, DateTime? CompletedAt, string? ErrorCode, string Guidance);
public sealed record EkycConfiguration(string Provider, bool DemoOnly, bool Available, bool AutoApprove, string ConsentVersion,
    int MaxImageBytes, int AttemptsPerDay, int CooldownSeconds, string Notice);
