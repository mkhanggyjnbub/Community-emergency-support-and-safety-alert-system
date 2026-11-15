using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class RescueArrivalService(
    IRescueRepository rescues,
    ISosRealtimePublisher realtime) : IRescueArrivalService
{
    internal const double ArrivalRadiusMeters = 100d;
    private const double EarthRadiusMeters = 6_371_000d;

    public async Task EvaluateAsync(
        Guid supporterUserId,
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        var rescue = await rescues.GetArrivalCandidateAsync(supporterUserId, cancellationToken);
        if (rescue is null) return;

        var destination = rescue.SosRequest.LastLocation ?? rescue.SosRequest.Location;
        if (DistanceMeters(latitude, longitude, destination.Y, destination.X) > ArrivalRadiusMeters)
            return;

        rescue.Status = "arrived";
        rescues.Update(rescue);
        await rescues.SaveChangesAsync(cancellationToken);
        await realtime.PublishRescueStatusChangedAsync(
            rescue.SosRequestId,
            rescue.RescueRequestId,
            rescue.Status,
            cancellationToken);
    }

    internal static double DistanceMeters(
        double latitudeA,
        double longitudeA,
        double latitudeB,
        double longitudeB)
    {
        static double ToRadians(double value) => value * Math.PI / 180d;

        var latitudeDelta = ToRadians(latitudeB - latitudeA);
        var longitudeDelta = ToRadians(longitudeB - longitudeA);
        var originLatitude = ToRadians(latitudeA);
        var destinationLatitude = ToRadians(latitudeB);
        var haversine = Math.Pow(Math.Sin(latitudeDelta / 2d), 2d) +
            Math.Cos(originLatitude) * Math.Cos(destinationLatitude) *
            Math.Pow(Math.Sin(longitudeDelta / 2d), 2d);
        return 2d * EarthRadiusMeters * Math.Asin(Math.Min(1d, Math.Sqrt(haversine)));
    }
}
