namespace SOS.BLL.DTOs.Map;

public sealed record SubmitSafetyVerificationRequest(
    Guid ClientResponseId,
    string TargetType,
    Guid TargetId,
    string Response,
    double Latitude,
    double Longitude);

public sealed record SafetyVerificationResponse(
    Guid VerificationId,
    string TargetType,
    Guid TargetId,
    string Response,
    int DangerousCount,
    int SafeCount,
    int UnknownCount,
    string Assessment,
    bool TargetArchived,
    DateTime RecordedAt,
    bool TargetExtended = false,
    DateTime? ExtendedUntil = null);

public sealed record SafetyVerificationTargetResponse(
    string TargetType,
    Guid TargetId);
