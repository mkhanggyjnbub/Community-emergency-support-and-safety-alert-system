using SOS.BLL.Policies.Credibility;
using Microsoft.Extensions.Configuration;
using NetTopologySuite.Geometries;
using SOS.DAL.Entities;

namespace SOS.BLL.Services.Implementations;

// Manual coordination policy; automatic SOS dispatch retains its radius progression.
internal static class SupporterEligibility
{
    internal static readonly TimeSpan LocationMaxAge = TimeSpan.FromMinutes(6);
    internal static readonly TimeSpan FutureTolerance = TimeSpan.FromSeconds(30);
    internal static double Radius(IConfiguration? configuration)
    {
        var radius = configuration?.GetValue<double?>("SupporterCoordination:RadiusKm") ?? 10;
        if (!double.IsFinite(radius) || radius <= 0 || radius > 100)
            throw new InvalidOperationException("SupporterCoordination:RadiusKm must be greater than 0 and at most 100.");
        return radius;
    }
    internal static bool ValidLocation(Point? location) => location is not null && !location.IsEmpty
        && double.IsFinite(location.X) && double.IsFinite(location.Y)
        && location.X is >= -180 and <= 180 && location.Y is >= -90 and <= 90;

    internal static bool Fresh(AppUser user, DateTime now) => ValidLocation(user.SupportLocation)
        && user.SupportLocationCapturedAt is DateTime captured
        && captured >= now - LocationMaxAge && captured <= now + FutureTolerance;

    internal static string? Unavailable(
        AppUser user,
        Guid requester,
        Point origin,
        DateTime now,
        double radius,
        bool allowProbationRecovery = false)
    {
        if (user.AppUserId == requester) return "Cannot support your own SOS";
        var isActiveSupporter = user.UserType == "Supporter" && user.Status == "active" &&
                                user.SupporterStatus == "active";
        var isProbationRecovery = allowProbationRecovery && user.UserType == "Supporter" &&
                                  user.Status == "active" && user.SupporterStatus == "probation";
        if (!isActiveSupporter && !isProbationRecovery) return "Supporter account is not active";
        if (user.CredibilityScore < CredibilityLevels.WarningMinimumScore) return $"Credibility score below {CredibilityLevels.WarningMinimumScore}";
        if (user.SuspensionIsPermanent || user.SuspendedUntil > now) return "Supporter account is suspended";
        if (!isProbationRecovery && !user.IsAvailableForSupport) return "Not Ready to help";
        if (!ValidLocation(user.SupportLocation) || user.SupportLocationCapturedAt is null) return "Location unavailable";
        if (!Fresh(user, now)) return "Location outdated or timestamp invalid";
        if (!ValidLocation(origin)) return "SOS location unavailable";
        if (SupporterSearchService.DistanceKm(origin.Y, origin.X, user.SupportLocation!.Y, user.SupportLocation.X) > radius)
            return "Outside coordination radius";
        return null;
    }
}
