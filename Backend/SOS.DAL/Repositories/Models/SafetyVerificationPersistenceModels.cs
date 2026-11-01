namespace SOS.DAL.Repositories.Models;

public sealed record CreateSafetyVerificationData(
    Guid VerificationId,
    Guid UserId,
    string TargetType,
    Guid TargetId,
    string Response,
    double Latitude,
    double Longitude,
    DateTime CreatedAt);

public sealed record SafetyVerificationData(
    Guid VerificationId,
    Guid UserId,
    string TargetType,
    Guid TargetId,
    string Response,
    double Latitude,
    double Longitude,
    DateTime CreatedAt);

public sealed record SafetyVerificationSummaryData(
    int DangerousCount,
    int SafeCount,
    int UnknownCount);
