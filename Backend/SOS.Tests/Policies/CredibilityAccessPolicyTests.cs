using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Exceptions;

namespace SOS.Tests.Policies;

[TestClass]
public sealed class CredibilityAccessPolicyTests
{
    private readonly CredibilityAccessPolicy _policy = new();

    [TestMethod]
    [DataRow(100, CredibilityLevel.Excellent, DisplayName = "UT204_01_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(90, CredibilityLevel.Excellent, DisplayName = "UT204_02_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(89, CredibilityLevel.Good, DisplayName = "UT204_03_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(80, CredibilityLevel.Good, DisplayName = "UT204_04_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(79, CredibilityLevel.Warning, DisplayName = "UT204_05_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(50, CredibilityLevel.Warning, DisplayName = "UT204_06_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(49, CredibilityLevel.Restricted, DisplayName = "UT204_07_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(20, CredibilityLevel.Restricted, DisplayName = "UT204_08_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(19, CredibilityLevel.Critical, DisplayName = "UT204_09_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    [DataRow(0, CredibilityLevel.Critical, DisplayName = "UT204_10_CredibilityLevelsGetLevel_GetLevelUsesCentralizedBoundaries_ReturnsTheExpectedLevelForEachScore")]
    public void GetLevel_UsesCentralizedBoundaries(int score, CredibilityLevel expected)
    {
        // Arrange: Chuẩn bị điểm tại biên của các mức uy tín.
        // Act: Thực hiện tính mức uy tín.
        // Assert: Xác minh mức uy tín đúng theo điểm của từng hàng.
        Assert.AreEqual(expected, CredibilityLevels.GetLevel(score));
    }

    [TestMethod]
    [DataRow(-1, DisplayName = "UT204_11_CredibilityLevelsGetLevel_GetLevelRejectsScoreOutsideDatabaseRange_ThrowsArgumentOutOfRangeException")]
    [DataRow(101, DisplayName = "UT204_12_CredibilityLevelsGetLevel_GetLevelRejectsScoreOutsideDatabaseRange_ThrowsArgumentOutOfRangeException")]
    public void GetLevel_RejectsScoreOutsideDatabaseRange(int score)
    {
        // Arrange: Chuẩn bị điểm ngay ngoài đoạn 0 đến 100.
        // Act: Thực hiện tính mức uy tín.
        // Assert: Xác minh trả lỗi ArgumentOutOfRangeException.
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => CredibilityLevels.GetLevel(score));
    }

    [TestMethod]
    [TestCategory("UT202-01")]
    public void UT202_01_Evaluate_RestrictedCommentCreation_IsLimitedToFivePerDay()
    {
        // Arrange: Chuẩn bị 49 điểm và quyền tạo bình luận.
        // Act: Thực hiện đánh giá quyền tạo bình luận.
        // Assert: Xác minh cho phép tối đa 5 bình luận trong 1440 phút.
        var restricted = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, 49);

        Assert.IsTrue(restricted.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Limit, restricted.AccessMode);
        Assert.AreEqual(5, restricted.MaxUsage);
        Assert.AreEqual(1440, restricted.WindowMinutes);
    }

    [TestMethod]
    [DataRow(90, "ALLOW", null, null, DisplayName = "UT202_02_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(89, "LIMIT", 20, 1440, DisplayName = "UT202_03_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(80, "LIMIT", 20, 1440, DisplayName = "UT202_04_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(79, "LIMIT", 10, 1440, DisplayName = "UT202_05_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(50, "LIMIT", 10, 1440, DisplayName = "UT202_06_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(49, "LIMIT", 5, 1440, DisplayName = "UT202_07_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(20, "LIMIT", 5, 1440, DisplayName = "UT202_08_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(19, "BLOCK", null, null, DisplayName = "UT202_09_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    [DataRow(0, "BLOCK", null, null, DisplayName = "UT202_10_Evaluate_CommentCreation_UsesCredibilityMatrix")]
    public void Evaluate_CommentCreation_UsesCredibilityMatrix(
        int score, string expectedMode, int? expectedLimit, int? expectedWindow)
    {
        // Arrange: Chuẩn bị điểm và giới hạn cho từng hàng quy tắc bình luận.
        // Act: Thực hiện đánh giá quyền tạo bình luận.
        // Assert: Xác minh đúng chế độ, hạn mức và thời gian của từng hàng.
        var result = _policy.Evaluate(CredibilityFeatureCodes.CommentCreate, score);

        Assert.AreEqual(expectedMode != CredibilityAccessModes.Block, result.IsAllowed);
        Assert.AreEqual(expectedMode, result.AccessMode);
        Assert.AreEqual(expectedLimit, result.MaxUsage);
        Assert.AreEqual(expectedWindow, result.WindowMinutes);
    }

    [TestMethod]
    [TestCategory("UT202-11")]
    public void UT202_11_Evaluate_ReportCreation_UsesRateLimitAndReviewModes()
    {
        // Arrange: Chuẩn bị điểm 49 và 19 khi tạo báo cáo.
        // Act: Thực hiện đánh giá quyền tạo báo cáo.
        // Assert: Xác minh giới hạn 3 hoặc 2 báo cáo mỗi ngày và phải duyệt.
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
    [DataRow(CredibilityFeatureCodes.SupporterRegister, DisplayName = "UT202_12_Evaluate_SupporterEntryFeatures_RequireFiftyPoints")]
    [DataRow(CredibilityFeatureCodes.SupporterAvailability, DisplayName = "UT202_13_Evaluate_SupporterEntryFeatures_RequireFiftyPoints")]
    [DataRow(CredibilityFeatureCodes.SupporterAcceptRescue, DisplayName = "UT202_14_Evaluate_SupporterEntryFeatures_RequireFiftyPoints")]
    public void Evaluate_SupporterEntryFeatures_RequireFiftyPoints(string featureCode)
    {
        // Arrange: Chuẩn bị tính năng Supporter và điểm 49 hoặc 50.
        // Act: Thực hiện kiểm tra quyền tại hai phía của ngưỡng.
        // Assert: Xác minh cho phép ở 50 điểm và từ chối ở 49 điểm.
        Assert.IsTrue(_policy.Evaluate(featureCode, 50).IsAllowed);
        var denied = _policy.Evaluate(featureCode, 49);
        Assert.IsFalse(denied.IsAllowed);
        Assert.AreEqual(50, denied.RequiredScore);
    }

    [TestMethod]
    [TestCategory("UT202-15")]
    public void UT202_15_Evaluate_SafetyCircle_RemainsAvailableAtCriticalLevel()
    {
        // Arrange: Chuẩn bị điểm uy tín 19 và 20.
        // Act: Thực hiện đánh giá quyền quản lý Safety Circle.
        // Assert: Xác minh cả hai mức điểm đều được quản lý Safety Circle.
        Assert.IsTrue(_policy.Evaluate(CredibilityFeatureCodes.SafetyCircleManage, 20).IsAllowed);
        var critical = _policy.Evaluate(CredibilityFeatureCodes.SafetyCircleManage, 19);
        Assert.IsTrue(critical.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, critical.AccessMode);
    }

    [TestMethod]
    [TestCategory("UT202-16")]
    public void UT202_16_Evaluate_RestrictedCreationAndUpdates_ApplyQuotaAndReviewRules()
    {
        // Arrange: Chuẩn bị 49 điểm với thao tác thêm hoặc sửa dữ liệu bản đồ.
        // Act: Thực hiện đánh giá ba thao tác bản đồ.
        // Assert: Xác minh yêu cầu duyệt cùng hạn mức 2 checkpoint và 1 tuyến mỗi ngày.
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
    [DataRow(89, 5, 3, DisplayName = "UT202_17_Evaluate_MapCreation_ProgressivelyTightensQuotas")]
    [DataRow(79, 3, 2, DisplayName = "UT202_18_Evaluate_MapCreation_ProgressivelyTightensQuotas")]
    [DataRow(49, 2, 1, DisplayName = "UT202_19_Evaluate_MapCreation_ProgressivelyTightensQuotas")]
    public void Evaluate_MapCreation_ProgressivelyTightensQuotas(
        int score, int expectedCheckpointLimit, int expectedRouteLimit)
    {
        // Arrange: Chuẩn bị điểm và hạn mức checkpoint, tuyến đường theo từng mức uy tín.
        // Act: Thực hiện đánh giá quyền tạo checkpoint và tuyến đường.
        // Assert: Xác minh đúng hạn mức và yêu cầu duyệt ở cả hai thao tác.
        var checkpoint = _policy.Evaluate(CredibilityFeatureCodes.CheckpointCreate, score);
        var route = _policy.Evaluate(CredibilityFeatureCodes.DangerousRouteCreate, score);

        Assert.AreEqual(CredibilityAccessModes.LimitReview, checkpoint.AccessMode);
        Assert.AreEqual(expectedCheckpointLimit, checkpoint.MaxUsage);
        Assert.AreEqual(expectedRouteLimit, route.MaxUsage);
        Assert.IsTrue(checkpoint.RequiresReview);
        Assert.IsTrue(route.RequiresReview);
    }

    [TestMethod]
    [TestCategory("UT201-01")]
    public void UT201_01_EnsureAllowed_DeniedFeature_ThrowsStructuredRestriction()
    {
        // Arrange: Chuẩn bị Supporter có 49 điểm và muốn nhận cứu hộ.
        // Act: Thực hiện yêu cầu quyền nhận cứu hộ.
        // Assert: Xác minh lỗi có mã FeatureRestricted và giữ mã tính năng gốc.
        var exception = Assert.ThrowsExactly<CredibilityAccessException>(() =>
            _policy.EnsureAllowed(CredibilityFeatureCodes.SupporterAcceptRescue, 49));

        Assert.AreEqual(CredibilityAccessErrorCodes.FeatureRestricted, exception.Code);
        Assert.AreEqual(CredibilityFeatureCodes.SupporterAcceptRescue, exception.Decision.FeatureCode);
    }

    [TestMethod]
    [TestCategory("UT202-20")]
    public void UT202_20_Evaluate_UnconfiguredEvidenceFeature_RemainsAvailable()
    {
        // Arrange: Chuẩn bị 19 điểm với tính năng Evidence không cấu hình hạn chế.
        // Act: Thực hiện đánh giá quyền cập nhật Evidence.
        // Assert: Xác minh chế độ trả về là ALLOW.
        var result = _policy.Evaluate(CredibilityFeatureCodes.PublicEvidenceUpdate, 19);

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, result.AccessMode);
    }

    [TestMethod]
    [DataRow(CredibilityFeatureCodes.CommentCreate, DisplayName = "UT202_21_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.CheckpointCreate, DisplayName = "UT202_22_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.CheckpointUpdate, DisplayName = "UT202_23_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.CheckpointDelete, DisplayName = "UT202_24_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.DangerousRouteCreate, DisplayName = "UT202_25_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.DangerousRouteUpdate, DisplayName = "UT202_26_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.DangerousRouteDelete, DisplayName = "UT202_27_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.SupporterRegister, DisplayName = "UT202_28_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.SupporterReady, DisplayName = "UT202_29_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    [DataRow(CredibilityFeatureCodes.RescueAccept, DisplayName = "UT202_30_Evaluate_CriticalLevel_BlocksRestrictedWrites")]
    public void Evaluate_CriticalLevel_BlocksRestrictedWrites(string featureCode)
    {
        // Arrange: Chuẩn bị 19 điểm và từng thao tác ghi bị hạn chế.
        // Act: Thực hiện đánh giá quyền thực hiện thao tác.
        // Assert: Xác minh chế độ BLOCK và không cho phép thao tác.
        var result = _policy.Evaluate(featureCode, 19);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Block, result.AccessMode);
    }

    [TestMethod]
    [TestCategory("UT202-31")]
    public void UT202_31_Evaluate_EmergencyFeature_RemainsAvailableAtZeroScore()
    {
        // Arrange: Chuẩn bị người dùng có 0 điểm uy tín.
        // Act: Thực hiện đánh giá quyền phát SOS.
        // Assert: Xác minh chế độ ALLOW ngay cả ở 0 điểm.
        var result = _policy.Evaluate(CredibilityFeatureCodes.SosTrigger, 0);

        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Allow, result.AccessMode);
    }

    [TestMethod]
    [TestCategory("UT202-32")]
    public void UT202_32_Evaluate_SuspendedAccount_OverridesFeatureRule()
    {
        // Arrange: Chuẩn bị tài khoản bị đình chỉ dù có 100 điểm.
        // Act: Thực hiện đánh giá quyền phát SOS theo chính sách đình chỉ.
        // Assert: Xác minh chế độ DENY và thông báo đình chỉ.
        var result = _policy.Evaluate(
            CredibilityFeatureCodes.SosTrigger,
            100,
            isAccountSuspended: true);

        Assert.IsFalse(result.IsAllowed);
        Assert.AreEqual(CredibilityAccessModes.Deny, result.AccessMode);
        StringAssert.Contains(result.Message, "suspended");
    }

    [TestMethod]
    [TestCategory("UT202-33")]
    public void UT202_33_Evaluate_UnknownFeatureCode_IsRejected()
    {
        // Arrange: Chuẩn bị mã tính năng TYPO_FEATURE không tồn tại.
        // Act: Thực hiện đánh giá quyền với mã không hợp lệ.
        // Assert: Xác minh trả lỗi ArgumentException.
        Assert.ThrowsExactly<ArgumentException>(() => _policy.Evaluate("TYPO_FEATURE", 100));
    }
}
