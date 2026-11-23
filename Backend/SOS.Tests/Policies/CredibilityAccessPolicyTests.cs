using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Exceptions;

namespace SOS.Tests.Policies;

[TestClass]
public sealed class CredibilityAccessPolicyTests
{
    private readonly CredibilityAccessPolicy _policy = new();

    [TestMethod]
    [DataRow(100, CredibilityLevel.Excellent)]
    [DataRow(90, CredibilityLevel.Excellent)]
    [DataRow(89, CredibilityLevel.Good)]
    [DataRow(80, CredibilityLevel.Good)]
    [DataRow(79, CredibilityLevel.Warning)]
    [DataRow(50, CredibilityLevel.Warning)]
    [DataRow(49, CredibilityLevel.Restricted)]
    [DataRow(20, CredibilityLevel.Restricted)]
    [DataRow(19, CredibilityLevel.Critical)]
    [DataRow(0, CredibilityLevel.Critical)]
    public void GetLevel_UsesCentralizedBoundaries(int score, CredibilityLevel expected)
    {
        Assert.AreEqual(expected, CredibilityLevels.GetLevel(score));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(101)]
    public void GetLevel_RejectsScoreOutsideDatabaseRange(int score)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => CredibilityLevels.GetLevel(score));
    }

    [TestMethod]
    public void Evaluate_RestrictedCommentCreation_IsLimitedToFivePerDay()
    {
        var restricted = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, 49);

        Assert.IsTrue(restricted.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Limit, restricted.AccessMode);
        Assert.AreEqual(5, restricted.MaxUsage);
        Assert.AreEqual(1440, restricted.WindowMinutes);
    }

    [TestMethod]
    [DataRow(90, "ALLOW", null, null)]
    [DataRow(89, "LIMIT", 20, 1440)]
    [DataRow(80, "LIMIT", 20, 1440)]
    [DataRow(79, "LIMIT", 10, 1440)]
    [DataRow(50, "LIMIT", 10, 1440)]
    [DataRow(49, "LIMIT", 5, 1440)]
    [DataRow(20, "LIMIT", 5, 1440)]
    [DataRow(19, "BLOCK", null, null)]
    [DataRow(0, "BLOCK", null, null)]
    public void Evaluate_CommentCreation_UsesCredibilityMatrix(
        int score, string expectedMode, int? expectedLimit, int? expectedWindow)
    {
        var result = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, score);

        Assert.AreEqual(expectedMode != CredibilityAccessModes.Block, result.IsAllowed);
        Assert.AreEqual(expectedMode, result.AccessMode);
        Assert.AreEqual(expectedLimit, result.MaxUsage);
        Assert.AreEqual(expectedWindow, result.WindowMinutes);
    }

    [TestMethod]
    public void Evaluate_ReportCreation_UsesRateLimitAndReviewModes()
    {
        var restricted = _policy.Evaluate(CredibilityFeatureCodes.ReportCreate, 49);
        var critical = _policy.Evaluate(CredibilityFeatureCodes.ReportCreate, 19);

        Assert.IsTrue(restricted.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.LimitReview, restricted.AccessMode);
        Assert.AreEqual(3, restricted.MaxUsage);
        Assert.AreEqual(1440, restricted.WindowMinutes);
        Assert.IsTrue(restricted.RequiresReview);
        Assert.IsTrue(critical.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.LimitReview, critical.AccessMode);
        Assert.AreEqual(2, critical.MaxUsage);
        Assert.AreEqual(1440, critical.WindowMinutes);
        Assert.IsTrue(critical.RequiresReview);
    }

    [TestMethod]
    [DataRow(CredibilityFeatureCodes.SupporterRegister)]
    [DataRow(CredibilityFeatureCodes.SupporterAvailability)]
    [DataRow(CredibilityFeatureCodes.SupporterAcceptRescue)]
    public void Evaluate_SupporterEntryFeatures_RequireFiftyPoints(string featureCode)
    {
        Assert.IsTrue(_policy.Evaluate(featureCode, 50).IsAllowed);
        var denied = _policy.Evaluate(featureCode, 49);
        Assert.IsFalse(denied.IsAllowed);
        Assert.AreEqual(50, denied.RequiredScore);
    }

    [TestMethod]
    public void Evaluate_SafetyCircle_RemainsAvailableAtCriticalLevel()
    {
        Assert.IsTrue(_policy.Evaluate(CredibilityFeatureCodes.SafetyCircleManage, 20).IsAllowed);
        var critical = _policy.Evaluate(CredibilityFeatureCodes.SafetyCircleManage, 19);
        Assert.IsTrue(critical.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, critical.AccessMode);
    }

    [TestMethod]
    public void Evaluate_RestrictedCreationAndUpdates_ApplyQuotaAndReviewRules()
    {
        var checkpointCreate = _policy.Evaluate(CredibilityFeatureCodes.CheckpointCreate, 49);
        var checkpointUpdate = _policy.Evaluate(CredibilityFeatureCodes.CheckpointUpdate, 49);
        var routeCreate = _policy.Evaluate(CredibilityFeatureCodes.DangerousRouteCreate, 49);

        Assert.AreEqual(CredibilityAccessModes.LimitReview, checkpointCreate.AccessMode);
        Assert.AreEqual(2, checkpointCreate.MaxUsage);
        Assert.AreEqual(1440, checkpointCreate.WindowMinutes);
        Assert.IsTrue(checkpointCreate.RequiresReview);
        Assert.AreEqual(CredibilityAccessModes.RequireReview, checkpointUpdate.AccessMode);
        Assert.IsTrue(checkpointUpdate.RequiresReview);
        Assert.AreEqual(CredibilityAccessModes.LimitReview, routeCreate.AccessMode);
        Assert.AreEqual(1, routeCreate.MaxUsage);
        Assert.AreEqual(1440, routeCreate.WindowMinutes);
    }

    [TestMethod]
    [DataRow(89, 5, 3)]
    [DataRow(79, 3, 2)]
    [DataRow(49, 2, 1)]
    public void Evaluate_MapCreation_ProgressivelyTightensQuotas(
        int score, int expectedCheckpointLimit, int expectedRouteLimit)
    {
        var checkpoint = _policy.Evaluate(CredibilityFeatureCodes.CheckpointCreate, score);
        var route = _policy.Evaluate(CredibilityFeatureCodes.DangerousRouteCreate, score);

        Assert.AreEqual(CredibilityAccessModes.LimitReview, checkpoint.AccessMode);
        Assert.AreEqual(expectedCheckpointLimit, checkpoint.MaxUsage);
        Assert.AreEqual(expectedRouteLimit, route.MaxUsage);
        Assert.IsTrue(checkpoint.RequiresReview);
        Assert.IsTrue(route.RequiresReview);
    }

    [TestMethod]
    public void EnsureAllowed_DeniedFeature_ThrowsStructuredRestriction()
    {
        var exception = Assert.ThrowsExactly<CredibilityAccessException>(() =>
            _policy.EnsureAllowed(CredibilityFeatureCodes.SupporterAcceptRescue, 49));

        Assert.AreEqual(CredibilityAccessErrorCodes.FeatureRestricted, exception.Code);
        Assert.AreEqual(CredibilityFeatureCodes.SupporterAcceptRescue, exception.Decision.FeatureCode);
    }

    [TestMethod]
    public void Evaluate_UnconfiguredEvidenceFeature_RemainsAvailable()
    {
        var result = _policy.Evaluate(CredibilityFeatureCodes.PublicEvidenceUpdate, 19);

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, result.AccessMode);
    }

    [TestMethod]
    [DataRow(CredibilityFeatureCodes.CommentCreate)]
    [DataRow(CredibilityFeatureCodes.CheckpointCreate)]
    [DataRow(CredibilityFeatureCodes.CheckpointUpdate)]
    [DataRow(CredibilityFeatureCodes.CheckpointDelete)]
    [DataRow(CredibilityFeatureCodes.DangerousRouteCreate)]
    [DataRow(CredibilityFeatureCodes.DangerousRouteUpdate)]
    [DataRow(CredibilityFeatureCodes.DangerousRouteDelete)]
    [DataRow(CredibilityFeatureCodes.SupporterRegister)]
    [DataRow(CredibilityFeatureCodes.SupporterReady)]
    [DataRow(CredibilityFeatureCodes.RescueAccept)]
    public void Evaluate_CriticalLevel_BlocksRestrictedWrites(string featureCode)
    {
        var result = _policy.Evaluate(featureCode, 19);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Block, result.AccessMode);
    }

    [TestMethod]
    public void Evaluate_EmergencyFeature_RemainsAvailableAtZeroScore()
    {
        var result = _policy.Evaluate(CredibilityFeatureCodes.SosTrigger, 0);

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, result.AccessMode);
    }

    [TestMethod]
    public void Evaluate_SuspendedAccount_OverridesFeatureRule()
    {
        var result = _policy.Evaluate(
            CredibilityFeatureCodes.SosTrigger,
            100,
            isAccountSuspended: true);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Deny, result.AccessMode);
        StringAssert.Contains(result.Message, "suspended");
    }

    [TestMethod]
    public void Evaluate_UnknownFeatureCode_IsRejected()
    {
        Assert.ThrowsExactly<ArgumentException>(() => _policy.Evaluate("TYPO_FEATURE", 100));
    }
}
