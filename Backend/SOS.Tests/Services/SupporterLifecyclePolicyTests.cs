using System.Text.Json.Nodes;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterLifecyclePolicyTests
{
    [TestMethod]
    [DataRow(95, 10, 5, 100)]
    [DataRow(100, 5, 0, 100)]
    [DataRow(3, -10, -3, 0)]
    [DataRow(40, 10, 10, 50)]
    public void SupportPointChange_IsClampedToInclusiveRange(
        int current,
        int requested,
        int expectedDelta,
        int expectedBalance)
    {
        var result = SupportPointPolicy.Apply(current, requested);

        Assert.AreEqual(expectedDelta, result.AppliedDelta);
        Assert.AreEqual(expectedBalance, result.NewBalance);
    }

    [TestMethod]
    public void SupportPointChange_HandlesIntegerOverflowWithoutWrapping()
    {
        Assert.AreEqual(100, SupportPointPolicy.Apply(50, int.MaxValue).NewBalance);
        Assert.AreEqual(0, SupportPointPolicy.Apply(50, int.MinValue).NewBalance);
    }

    [TestMethod]
    public void LifecycleJson_AppendsOncePerIdempotencyKeyAndFindsLatestDemotion()
    {
        var now = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var eventId = Guid.NewGuid();
        var lifecycleEvent = new SupporterLifecycleEvent(
            eventId, "automatic_demotion", "Supporter", "active",
            "Customer", "demoted", 29, 85, null, null, null,
            "LOW_SUPPORT_POINTS", "Balance dropped below 30.", null,
            now, "penalty:one:demoted");

        var once = SupporterLifecycleJson.Append(null, lifecycleEvent, now);
        var twice = SupporterLifecycleJson.Append(once, lifecycleEvent with { EventId = Guid.NewGuid() }, now);

        var events = JsonNode.Parse(twice)!["events"]!.AsArray();
        Assert.HasCount(1, events);
        Assert.AreEqual(eventId, SupporterLifecycleJson.LatestUnreinstatedDemotion(twice)!.EventId);
        Assert.AreEqual(1, SupporterLifecycleJson.DemotionCount(twice));
    }

    [TestMethod]
    public void LifecycleJson_ReinstatementClosesPreviousDemotion()
    {
        var demotedAt = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        var json = SupporterLifecycleJson.Append(null, new SupporterLifecycleEvent(
            Guid.NewGuid(), "automatic_demotion", "Supporter", "active",
            "Customer", "demoted", 29, 82, null, null, null,
            "LOW_SUPPORT_POINTS", "Demoted.", null, demotedAt, "demotion:1"), demotedAt);
        json = SupporterLifecycleJson.Append(json, new SupporterLifecycleEvent(
            Guid.NewGuid(), "reinstated", "Customer", "demoted",
            "Supporter", "probation", 50, 90, null, null, Guid.NewGuid(),
            "REINSTATEMENT_APPROVED", "Approved.", Guid.NewGuid(),
            demotedAt.AddDays(31), "reinstate:1"), demotedAt.AddDays(31));

        Assert.IsNull(SupporterLifecycleJson.LatestUnreinstatedDemotion(json));
        Assert.AreEqual(1, SupporterLifecycleJson.DemotionCount(json));
    }

    [TestMethod]
    public void LifecycleJson_ReinstatementProbationRemainsOpenUntilCompletionEvent()
    {
        var now = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var json = SupporterLifecycleJson.Append(null, new SupporterLifecycleEvent(
            Guid.NewGuid(), "reinstated", "Customer", "demoted",
            "Supporter", "probation", 50, 90, null, null, Guid.NewGuid(),
            "REINSTATEMENT_APPROVED", "Approved.", Guid.NewGuid(), now,
            "reinstate:open"), now);

        Assert.IsTrue(SupporterLifecycleJson.HasOpenReinstatementProbation(json));

        json = SupporterLifecycleJson.Append(json, new SupporterLifecycleEvent(
            Guid.NewGuid(), "probation_completed", "Supporter", "probation",
            "Supporter", "active", 65, 92, null, null, null,
            "PROBATION_REQUIREMENTS_MET", "Probation completed.", null,
            now.AddDays(14), "probation:complete"), now.AddDays(14));

        Assert.IsFalse(SupporterLifecycleJson.HasOpenReinstatementProbation(json));
    }
}
