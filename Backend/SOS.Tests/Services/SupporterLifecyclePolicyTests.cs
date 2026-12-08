using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Models;

namespace SOS.Tests.Services;

[TestClass]
public sealed class SupporterLifecyclePolicyTests
{
    [TestMethod]
    [DataRow(95, 10, 5, 100, DisplayName = "UT384_05_Apply_SupportPointChangeIsClampedToInclusiveRange95105100_SupportPointChangeIsClampedToInclusiveRange95105100")]
    [DataRow(100, 5, 0, 100, DisplayName = "UT384_02_Apply_SupportPointChangeIsClampedToInclusiveRange10050100_SupportPointChangeIsClampedToInclusiveRange10050100")]
    [DataRow(3, -10, -3, 0, DisplayName = "UT384_03_Apply_SupportPointChangeIsClampedToInclusiveRange31030_SupportPointChangeIsClampedToInclusiveRange31030")]
    [DataRow(40, 10, 10, 50, DisplayName = "UT384_04_Apply_SupportPointChangeIsClampedToInclusiveRange40101050_SupportPointChangeIsClampedToInclusiveRange40101050")]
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
    [TestCategory("UT384-01")]
    public void UT384_01_Apply_SupportPointChangeHandlesIntegerOverflowWithoutWrapping_SupportPointChangeHandlesIntegerOverflowWithoutWrapping()
    {
        Assert.AreEqual(100, SupportPointPolicy.Apply(50, int.MaxValue).NewBalance);
        Assert.AreEqual(0, SupportPointPolicy.Apply(50, int.MinValue).NewBalance);
    }

    [TestMethod]
    [TestCategory("UT385-01")]
    public void UT385_01_SupporterLifecycleJson_LifecycleJsonAppendsOncePerIdempotencyKeyAndFindsLatestDemotion_LifecycleJsonAppendsOncePerIdempotencyKeyAndFindsLatestDemotion()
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
    [TestCategory("UT385-03")]
    public void UT385_03_SupporterLifecycleJson_LifecycleJsonReinstatementClosesPreviousDemotion_LifecycleJsonReinstatementClosesPreviousDemotion()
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
    [TestCategory("UT385-02")]
    public void UT385_02_SupporterLifecycleJson_LifecycleJsonApprovedAppealReversalClosesAndRemovesDemotionFromCooldownCount_LifecycleJsonApprovedAppealReversalClosesAndRemovesDemotionFromCooldownCount()
    {
        var demotedAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var sourceHistoryId = Guid.NewGuid();
        var json = SupporterLifecycleJson.Append(null, new SupporterLifecycleEvent(
            Guid.NewGuid(), "automatic_demotion", "Supporter", "probation",
            "Customer", "demoted", 20, 90, sourceHistoryId, null, null,
            "LOW_SUPPORT_POINTS", "Deduction caused demotion.", null,
            demotedAt, "demotion:appealed"), demotedAt);
        json = SupporterLifecycleJson.Append(json, new SupporterLifecycleEvent(
            Guid.NewGuid(), "demotion_reversed", "Customer", "demoted",
            "Supporter", "probation", 40, 90, Guid.NewGuid(), null, null,
            "SOURCE_DEDUCTION_RESTORED", "The source deduction was restored.", Guid.NewGuid(),
            demotedAt.AddDays(2), "restore:reversed"), demotedAt.AddDays(2));

        Assert.IsNull(SupporterLifecycleJson.LatestUnreinstatedDemotion(json));
        Assert.AreEqual(0, SupporterLifecycleJson.DemotionCount(json));
    }

    [TestMethod]
    [TestCategory("UT385-04")]
    public void UT385_04_SupporterLifecycleJson_LifecycleJsonReinstatementProbationRemainsOpenUntilCompletionEvent_LifecycleJsonReinstatementProbationRemainsOpenUntilCompletionEvent()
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

    [TestMethod]
    [TestCategory("UT379-01")]
    public async Task UT379_01_ApplyApprovedRestorationAsync_ApprovedLinkedRestoreCancelsPendingDemotionAtRecoveredThreshold_ApprovedLinkedRestoreCancelsPendingDemotionAtRecoveredThreshold()
    {
        var now = new DateTime(2026, 11, 24, 0, 0, 0, DateTimeKind.Utc);
        var sourceHistoryId = Guid.NewGuid();
        var performance = new SupporterPerformance
        {
            SupporterUserId = Guid.NewGuid(),
            CurrentSupportPoints = 35
        };
        var user = new AppUser
        {
            AppUserId = performance.SupporterUserId,
            UserType = "Supporter",
            SupporterStatus = "demotion_pending",
            IsAvailableForSupport = false,
            CredibilityScore = 90
        };
        performance.LifecycleData = SupporterLifecycleJson.Append(null,
            new SupporterLifecycleEvent(
                Guid.NewGuid(), "demotion_pending", "Supporter", "active",
                "Supporter", "demotion_pending", 20, 90, sourceHistoryId, null, null,
                "LOW_SUPPORT_POINTS_PENDING_HANDOVER", "Finish the active rescue.", null,
                now.AddHours(-1), "pending:linked"), now.AddHours(-1));
        await using var db = new SosDbContext(
            new DbContextOptionsBuilder<SosDbContext>()
                .UseNpgsql("Host=localhost;Database=not_used;Username=not_used",
                    options => options.UseNetTopologySuite())
                .Options);

        await SupporterLifecyclePersistence.ApplyApprovedRestorationAsync(
            db, user, performance, sourceHistoryId, Guid.NewGuid(), Guid.NewGuid(),
            "Approved appeal.", now, Guid.NewGuid(), default);

        Assert.AreEqual("Supporter", user.UserType);
        Assert.AreEqual("probation", user.SupporterStatus);
        Assert.AreEqual("pending_demotion_cancelled",
            SupporterLifecycleJson.ReadEvents(performance.LifecycleData).First().EventType);
    }
}
