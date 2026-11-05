using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IMapSafetyVerificationRepository
{
    Task<SafetyVerificationData?> GetByIdAsync(
        Guid verificationId,
        CancellationToken cancellationToken = default);

    Task<bool> HasResponseAsync(
        Guid userId,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SafetyVerificationData>> GetByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SafetyVerificationData> CreateAsync(
        CreateSafetyVerificationData verification,
        CancellationToken cancellationToken = default);

    Task<SafetyVerificationSummaryData> GetSummaryAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);

    Task<bool> ArchiveTargetAsync(
        string targetType,
        Guid targetId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default);

    Task<bool> ExtendTargetExpirationAsync(
        string targetType,
        Guid targetId,
        DateTime expiresAt,
        DateTime updatedAt,
        CancellationToken cancellationToken = default);
}
