using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapHazardAiClient
{
    bool IsEnabled { get; }
    string ModelVersion { get; }

    Task<MapHazardAiResult> AnalyzeAsync(
        MapHazardAiRequest request,
        CancellationToken cancellationToken = default);
}
