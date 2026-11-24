using SOS.BLL.DTOs.SupporterPerformance;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Models;

namespace SOS.BLL.Mappings;

internal static class SupporterLifecycleMappings
{
    public static SupporterLifecycleSummaryDto? ToLifecycleSummary(this AppUser user, DateTime now)
    {
        var performance = user.SupporterPerformance;
        if (performance is null) return null;

        var events = SupporterLifecycleJson.ReadEvents(performance.LifecycleData);
        var demotions = events
            .Where(item => item.EventType is "automatic_demotion" or "manual_demotion" or "hard_demotion")
            .OrderByDescending(item => item.EffectiveAt)
            .ToArray();
        var latestOpenDemotion = SupporterLifecycleJson.LatestUnreinstatedDemotion(performance.LifecycleData);
        var effectiveDemotionCount = SupporterLifecycleJson.DemotionCount(performance.LifecycleData);
        DateTime? cooldownUntil = null;
        if (latestOpenDemotion is not null)
        {
            var recentCount = SupporterLifecycleJson.DemotionCount(
                performance.LifecycleData, now.AddMonths(-12));
            var waitDays = recentCount >= 3 ? 90 : effectiveDemotionCount >= 2 ? 60 : 30;
            cooldownUntil = latestOpenDemotion.EffectiveAt.AddDays(waitDays);
        }

        var status = user.SupporterStatus?.ToLowerInvariant();
        var (label, description) = status switch
        {
            "active" => ("Active", "You can turn on Ready and receive new rescue missions."),
            "probation" => ("Probation", "Ready and public rescue acceptance are locked. A Dispatcher may assign controlled recovery missions so you can regain Support Points."),
            "demotion_pending" => ("Demotion pending", "Finish or hand over current rescues. No new rescue missions can be accepted."),
            "demoted" => ("Demoted", "Your account is now a Customer. Reinstatement is subject to credibility and cooldown rules."),
            "suspended" => ("Suspended", "Supporter activity is temporarily suspended."),
            "inactive" => ("Inactive", "Supporter access is inactive."),
            "pending" => ("Pending", "Supporter access is awaiting approval."),
            _ => ("Not a Supporter", "This account does not currently have active Supporter access.")
        };
        var canReceive = string.Equals(user.UserType, "Supporter", StringComparison.OrdinalIgnoreCase) &&
                         status == "active";
        var canRequest = status == "demoted" && user.CredibilityScore >= 80 &&
                         (!cooldownUntil.HasValue || cooldownUntil <= now);

        return new SupporterLifecycleSummaryDto(
            user.UserType,
            user.SupporterStatus,
            label,
            description,
            canReceive,
            effectiveDemotionCount,
            demotions.FirstOrDefault()?.EffectiveAt,
            demotions.FirstOrDefault()?.Reason,
            cooldownUntil,
            canRequest,
            events.Select(item => new SupporterLifecycleEventDto(
                item.EventId, item.EventType, item.FromUserType, item.FromSupporterStatus,
                item.ToUserType, item.ToSupporterStatus, item.SupportPointsAtEvent,
                item.CredibilityScoreAtEvent, item.ReasonCode, item.Reason, item.EffectiveAt))
                .ToArray());
    }
}
