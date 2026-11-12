using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Interfaces;

public interface IRouteRiskRepository
{
    Task<IReadOnlyList<RouteRiskHazardData>> GetHazardsAlongRouteAsync(
        IReadOnlyList<RouteRiskCoordinateData> coordinates,
        double checkpointDistanceMeters,
        double dangerousRouteBufferMeters,
        CancellationToken cancellationToken = default);
}
