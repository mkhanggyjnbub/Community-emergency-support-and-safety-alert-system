using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IMapAiAnalysisRepository
{
    Task<MapAiAnalysisData?> GetLatestAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);

    Task<MapAiAnalysisData> CreateAsync(
        string targetType,
        Guid targetId,
        string resultPayload,
        decimal confidenceScore,
        string modelVersion,
        DateTime createdAt,
        CancellationToken cancellationToken = default);
}
