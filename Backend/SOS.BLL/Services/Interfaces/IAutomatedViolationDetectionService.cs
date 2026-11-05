namespace SOS.BLL.Services.Interfaces;

public interface IAutomatedViolationDetectionService
{
    Task EvaluateSosCreatedAsync(
        Guid requesterUserId,
        Guid sosRequestId,
        DateTime triggeredAt,
        CancellationToken cancellationToken = default);

    Task ScanOverdueBehaviorAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}
