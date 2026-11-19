using SOS.BLL.Policies.Credibility;
using SOS.BLL.DTOs.Supporters;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
namespace SOS.BLL.Services.Implementations;
// Manual coordination only: the existing SOS dispatch implementation is intentionally unchanged.
public sealed class SupporterSearchService(ISupporterCoordinationRepository repository, TimeProvider clock) : ISupporterSearchService
{
    public async Task<IReadOnlyList<NearbySupporter>> FindAsync(double latitude, double longitude, double radiusKm, Guid? excludeUserId, CancellationToken ct)
    {
        Validate(latitude, longitude, radiusKm);
        var now = clock.GetUtcNow().UtcDateTime;
        var users = await repository.CandidatesAsync(now - SupporterEligibility.LocationMaxAge, ct);
        return users.Where(u => u.AppUserId != excludeUserId && SupporterEligibility.Fresh(u, now)
                && u.CredibilityScore >= CredibilityLevels.WarningMinimumScore
                && !u.SuspensionIsPermanent && !(u.SuspendedUntil > now))
            .Select(u => new NearbySupporter(Summary(u, now), DistanceKm(latitude, longitude, u.SupportLocation!.Y, u.SupportLocation.X)))
            .Where(u => u.DistanceKm <= radiusKm).OrderBy(u => u.DistanceKm).ThenBy(u => u.Supporter.UserId).ToArray();
    }
    internal static void Validate(double latitude, double longitude, double radiusKm)
    {
        if (!double.IsFinite(latitude) || !double.IsFinite(longitude) || latitude is < -90 or > 90 || longitude is < -180 or > 180 || !double.IsFinite(radiusKm) || radiusKm is <= 0 or > 100)
            throw new RequestValidationException("Provide valid coordinates and a radius greater than 0 and no more than 100 km.");
    }
    internal static SupporterSummary Summary(AppUser u, DateTime now) => new(u.AppUserId, u.FullName, u.Email, u.PhoneNumber, u.Status, u.SupporterStatus, u.IsAvailableForSupport, SupporterEligibility.Fresh(u, now));
    internal static double DistanceKm(double lat, double lon, double otherLat, double otherLon)
    {
        const double rad = Math.PI / 180;
        var a = Math.Pow(Math.Sin((otherLat-lat)*rad/2),2) + Math.Cos(lat*rad)*Math.Cos(otherLat*rad)*Math.Pow(Math.Sin((otherLon-lon)*rad/2),2);
        return 6371.0088 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a,0,1)));
    }
}
