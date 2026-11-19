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
    public void Evaluate_RestrictedCommentCreation_IsDeniedUntilWarningLevel()
    {
        var denied = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, 49);
        var allowed = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, 50);

        Assert.IsFalse(denied.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Deny, denied.AccessMode);
        Assert.AreEqual(CredibilityLevels.WarningMinimumScore, denied.RequiredScore);
        Assert.IsTrue(allowed.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, allowed.AccessMode);
    }

    [TestMethod]
    [DataRow(90, true)]
    [DataRow(80, true)]
    [DataRow(50, true)]
    [DataRow(49, false)]
    [DataRow(20, false)]
    [DataRow(19, false)]
    [DataRow(0, false)]
    public void Evaluate_CommentCreation_EnforcesRequiredScore(int score, bool expectedAllowed)
    {
        var result = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, score);

        Assert.AreEqual(expectedAllowed, result.IsAllowed);
        Assert.AreEqual(
            expectedAllowed ? CredibilityAccessModes.Allow : CredibilityAccessModes.Deny,
            result.AccessMode);
    }

    [TestMethod]
    public void Evaluate_ReportCreation_UsesRateLimitAndReviewModes()
    {
        var restricted = _policy.Evaluate(CredibilityFeatureCodes.ReportCreate, 49);
        var critical = _policy.Evaluate(CredibilityFeatureCodes.ReportCreate, 19);

        Assert.IsTrue(restricted.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.RateLimit, restricted.AccessMode);
        StringAssert.Contains(restricted.Message, "3 reports per rolling hour");
        Assert.IsTrue(critical.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.RequireReview, critical.AccessMode);
        StringAssert.Contains(critical.Message, "require moderator review");
        StringAssert.Contains(critical.Message, "10 reports per minute");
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
    public void Evaluate_SafetyCircle_IsReadOnlyOnlyAtCriticalLevel()
    {
        Assert.IsTrue(_policy.Evaluate(CredibilityFeatureCodes.SafetyCircleManage, 20).IsAllowed);
        var critical = _policy.Evaluate(CredibilityFeatureCodes.SafetyCircleManage, 19);
        Assert.IsFalse(critical.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.ReadOnly, critical.AccessMode);
        StringAssert.Contains(critical.Message, "adding or removing Safety Circle members", StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(critical.Message, "Viewing members", StringComparison.Ordinal);
    }

    [TestMethod]
    public void Evaluate_CheckpointWrite_MessageExplainsRestrictedOperations()
    {
        var result = _policy.Evaluate(CredibilityFeatureCodes.CheckpointWrite, 49);

        StringAssert.Contains(result.Message, "Creating, updating, or deleting checkpoint contributions");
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
    public void Evaluate_CriticalEvidenceUpdate_IsReadOnly()
    {
        var result = _policy.Evaluate(CredibilityFeatureCodes.PublicEvidenceUpdate, 19);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.ReadOnly, result.AccessMode);
        Assert.AreEqual(CredibilityLevels.RestrictedMinimumScore, result.RequiredScore);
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
