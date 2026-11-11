using SOS.DAL.ExternalServices.Models;

namespace SOS.DAL.ExternalServices.Interfaces;

public interface IMapDirectionsClient
{
    Task<MapDirectionData?> GetRouteAsync(
        double originLatitude,
        double originLongitude,
        double destinationLatitude,
        double destinationLongitude,
        string profile,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MapDirectionData>> GetRoutesAsync(
        double originLatitude,
        double originLongitude,
        double destinationLatitude,
        double destinationLongitude,
        string profile,
        CancellationToken cancellationToken = default);
}
