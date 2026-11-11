using SOS.BLL.DTOs.Map;

namespace SOS.BLL.Services.Interfaces;

public interface IMapAiAnalysisService
{
    Task<MapAiAnalysisResponse> GetOrAnalyzeAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);
}
