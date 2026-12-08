using System.Linq.Expressions;
using Moq;
using SOS.BLL.DTOs.Reports;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Services.Implementations;
using SOS.DAL.Entities;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Exceptions;

namespace SOS.Tests.Services;

[TestClass]
public sealed class ReportServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _targetId = Guid.NewGuid();
    private readonly Mock<IReportRepository> _reports = new();
    private readonly Mock<ICommentRepository> _comments = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<ISosRequestRepository> _sos = new();

    [TestMethod]
    [DataRow("checkpoint", DisplayName = "UT292_14_CreateAsync_ForOwnMapItem_RejectsReport")]
    [DataRow("dangerous_route", DisplayName = "UT292_15_CreateAsync_ForOwnMapItem_RejectsReport")]
    public async Task CreateAsync_ForOwnMapItem_RejectsReport(string targetType)
    {
        // Arrange: Chuẩn bị đối tượng bản đồ thuộc chính người báo cáo.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối tự báo cáo.
        _comments.Setup(r => r.FindTargetAsync(targetType, _targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentTargetData(targetType, _targetId, "approved", OwnerUserId: _userId));

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().CreateAsync(_userId, new(targetType, _targetId, "Reason"), default));

        Assert.AreEqual("You cannot report a map item you created.", error.Message);
    }

    [TestMethod]
    [TestCategory("UT292-32")]
    public async Task UT292_32_CreateAsync_ForOwnSos_RejectsReport()
    {
        // Arrange: Chuẩn bị SOS đã giải quyết thuộc chính người báo cáo.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối báo cáo SOS của mình.
        _sos.Setup(r => r.GetByRequestIdAsync(_targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest { SosRequestId = _targetId, RequesterUserId = _userId, Status = "resolved" });

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service(userType: "Supporter").CreateAsync(_userId, new("sos", _targetId, "Reason"), default));

        Assert.AreEqual("You cannot report your own SOS request.", error.Message);
    }

    private readonly Mock<SOS.DAL.ExternalServices.Interfaces.IReportImageStorage> _images = new();
    private readonly DateTimeOffset _now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    private ReportService Service(string userStatus = "active", string userType = "Customer",
        int credibilityScore = 100, CredibilityAccessPolicy? policy = null,
        IReportModerationClient? moderation = null, IViolationBehaviorRepository? behaviors = null,
        ICredibilityAccessService? credibilityAccess = null)
    {
        _users.Setup(r => r.FirstOrDefaultAsync(It.IsAny<Expression<Func<AppUser, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { AppUserId = _userId, Status = userStatus, UserType = userType, CredibilityScore = credibilityScore });
        return new(_reports.Object, _comments.Object, new FixedTime(_now), _users.Object, _sos.Object, _images.Object,
            credibilityPolicy: policy, moderation: moderation, behaviors: behaviors, credibilityAccess: credibilityAccess);
    }

    private void VisibleTarget(string type, string status = "approved") =>
        _comments.Setup(r => r.FindTargetAsync(type, _targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentTargetData(type, _targetId, status));

    private ReportModerationTarget CommentForModeration => new("comment", _targetId, "published", null, "Text");

    private void PublishedComment(Guid? author = null) =>
        _comments.Setup(r => r.FindPublishedAsync(_targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentData(_targetId, author ?? Guid.NewGuid(), "Author", null, "Customer",
                _targetId, null, null, null, "Text", "published", _now.UtcDateTime, _now.UtcDateTime, 0));

    private void AllowCreate(string type) =>
        _reports.Setup(r => r.CreateIfNoActiveReportAsync(_userId, type, _targetId, "Reason",
                _now.UtcDateTime, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Report { ReportId = Guid.NewGuid(), Status = "pending", CreatedAt = _now.UtcDateTime });

    [TestMethod]
    [DataRow("checkpoint", DisplayName = "UT292_10_CreateAsync_PublicMapTarget_TrimsReasonAndUsesServerTime")]
    [DataRow("dangerous_route", DisplayName = "UT292_11_CreateAsync_PublicMapTarget_TrimsReasonAndUsesServerTime")]
    [DataRow("danger_zone", DisplayName = "UT292_12_CreateAsync_PublicMapTarget_TrimsReasonAndUsesServerTime")]
    public async Task Create_PublicMapTarget_TrimsReasonAndUsesServerTime(string type)
    {
        // Arrange: Chuẩn bị loại đối tượng viết hoa và lý do có khoảng trắng.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống lưu lý do đã làm sạch với giờ máy chủ.
        VisibleTarget(type);
        AllowCreate(type);
        var result = await Service(userType: "Supporter").CreateAsync(_userId,
            new(type.ToUpperInvariant(), _targetId, "  Reason  "), default);
        Assert.AreEqual(type, result.TargetType);
        Assert.AreEqual(_targetId, result.TargetId);
        Assert.AreEqual("pending", result.Status);
        Assert.AreEqual(_now.UtcDateTime, result.CreatedAt);
        _reports.Verify(r => r.CreateIfNoActiveReportAsync(_userId, type, _targetId, "Reason", _now.UtcDateTime,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT293-02")]
    public async Task UT293_02_CreateCommentReportAsync_CreateComment_LegacyEndpointSharesValidationAndPersistence()
    {
        // Arrange: Chuẩn bị bình luận đã công khai.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống tạo qua luồng lưu báo cáo chung.
        PublishedComment(); VisibleTarget("checkpoint"); AllowCreate("comment");
        var result = await Service().CreateCommentReportAsync(_userId, _targetId, "Reason", default);
        Assert.AreEqual(_targetId, result.CommentId);
        _reports.Verify(r => r.CreateIfNoActiveReportAsync(_userId, "comment", _targetId, "Reason",
            _now.UtcDateTime, It.IsAny<CancellationToken>()), Times.Once);
        _reports.Verify(r => r.CreateCommentReportAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(100d, true, "confirm", "pending", DisplayName = "UT292_03_CreateAsync_CreateComment_AssessesOnceAfterInsert")]
    [DataRow(95d, true, "confirm", "pending", DisplayName = "UT292_04_CreateAsync_CreateComment_AssessesOnceAfterInsert")]
    [DataRow(94.9d, true, "review", "pending", DisplayName = "UT292_05_CreateAsync_CreateComment_AssessesOnceAfterInsert")]
    [DataRow(50d, true, "review", "pending", DisplayName = "UT292_06_CreateAsync_CreateComment_AssessesOnceAfterInsert")]
    [DataRow(49.9d, true, "reject", "invalid", DisplayName = "UT292_07_CreateAsync_CreateComment_AssessesOnceAfterInsert")]
    [DataRow(0d, false, "review", "pending", DisplayName = "UT292_08_CreateAsync_CreateComment_AssessesOnceAfterInsert")]
    public async Task CreateComment_AssessesOnceAfterInsert(double score, bool sufficient,
        string recommendation, string status)
    {
        // Arrange: Chuẩn bị điểm phân tích và trạng thái kỳ vọng trong từng bộ dữ liệu.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống chỉ phân tích sau khi lưu và lưu đúng đề xuất.
        PublishedComment();
        VisibleTarget("checkpoint");
        var id = Guid.NewGuid();
        var behaviorId = Guid.NewGuid();
        var behavior = new Mock<IViolationBehaviorRepository>();
        behavior.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ViolationBehavior { BehaviorId = behaviorId, BehaviorName = "Spam", IsActive = true });
        var inserted = false;
        _reports.Setup(r => r.CreateWithBehaviorAsync(_userId, "comment", _targetId, "Spam - Reason",
                _now.UtcDateTime, behaviorId, null, It.IsAny<CancellationToken>()))
            .Callback(() => inserted = true)
            .ReturnsAsync(new Report { ReportId = id, Status = "pending", CreatedAt = _now.UtcDateTime });
        var moderation = new Mock<IReportModerationClient>();
        moderation.SetupGet(client => client.IsEnabled).Returns(true);
        moderation.Setup(client => client.AnalyzeAsync("Reason", "Spam", CommentForModeration, It.IsAny<CancellationToken>()))
            .Callback(() => Assert.IsTrue(inserted))
            .ReturnsAsync(new ReportModerationAssessment((decimal)score, 0.9m, sufficient, "Assessment", "model"));
        _reports.Setup(r => r.SaveAiAnalysisAsync(id, CommentForModeration, It.IsAny<ReportAiAnalysisData>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(recommendation == "reject");

        var result = await Service(moderation: moderation.Object, behaviors: behavior.Object)
            .CreateAsync(_userId, new("comment", _targetId, "Reason") { BehaviorId = behaviorId }, default);

        Assert.AreEqual(status, result.Status);
        moderation.Verify(client => client.AnalyzeAsync("Reason", "Spam", CommentForModeration, It.IsAny<CancellationToken>()), Times.Once);
        _reports.Verify(r => r.SaveAiAnalysisAsync(id, CommentForModeration,
            It.Is<ReportAiAnalysisData>(a => a.MatchScore == (decimal)score && a.Recommendation == recommendation),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow("checkpoint", DisplayName = "UT292_23_CreateAsync_Create_AssessesMapOrSosReportWithTargetSpecificEvidence")]
    [DataRow("dangerous_route", DisplayName = "UT292_24_CreateAsync_Create_AssessesMapOrSosReportWithTargetSpecificEvidence")]
    [DataRow("danger_zone", DisplayName = "UT292_25_CreateAsync_Create_AssessesMapOrSosReportWithTargetSpecificEvidence")]
    [DataRow("sos", DisplayName = "UT292_26_CreateAsync_Create_AssessesMapOrSosReportWithTargetSpecificEvidence")]
    public async Task Create_AssessesMapOrSosReportWithTargetSpecificEvidence(string type)
    {
        // Arrange: Chuẩn bị đối tượng bản đồ hoặc SOS có đủ điều kiện.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống gửi đúng dữ liệu phân tích của từng đối tượng và không lộ nội dung SOS riêng tư.
        var behaviorId = Guid.NewGuid();
        var behavior = new Mock<IViolationBehaviorRepository>();
        behavior.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ViolationBehavior { BehaviorId = behaviorId, BehaviorName = "False information", IsActive = true });
        var isSos = type == "sos";
        ReportModerationTarget target;
        if (isSos)
        {
            _sos.Setup(r => r.GetByRequestIdAsync(_targetId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new SosRequest
                {
                    SosRequestId = _targetId, Status = "resolved", DangerLevel = "high",
                    MessageSnapshot = "private incident details",
                    RescueRequests = [new RescueRequest { SupporterUserId = _userId, Status = "completed" }]
                });
            target = new(type, _targetId, "resolved", "high", null);
        }
        else
        {
            _comments.Setup(r => r.FindTargetAsync(type, _targetId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new CommentTargetData(type, _targetId, "approved", "Original title", "Original description"));
            target = new(type, _targetId, "approved", "Original title", "Original description");
        }

        var reportId = Guid.NewGuid();
        _reports.Setup(r => r.CreateWithBehaviorAsync(_userId, type, _targetId, "False information - Reason",
                _now.UtcDateTime, behaviorId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Report { ReportId = reportId, Status = "pending", CreatedAt = _now.UtcDateTime });
        var moderation = new Mock<IReportModerationClient>();
        moderation.SetupGet(client => client.IsEnabled).Returns(true);
        var providerReason = isSos ? "SOS report submitted" : "Reason";
        moderation.Setup(client => client.AnalyzeAsync(providerReason, "False information", target, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportModerationAssessment(10, 0.99m, true, "Assessment", "model"));
        _reports.Setup(r => r.SaveAiAnalysisAsync(reportId, target, It.IsAny<ReportAiAnalysisData>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(!isSos);

        var result = await Service(userType: isSos ? "Supporter" : "Customer", moderation: moderation.Object, behaviors: behavior.Object)
            .CreateAsync(_userId, new(type, _targetId, "Reason") { BehaviorId = behaviorId }, default);

        Assert.AreEqual(isSos ? "pending" : "invalid", result.Status);
        moderation.Verify(client => client.AnalyzeAsync(providerReason, "False information", target, It.IsAny<CancellationToken>()), Times.Once);
        _reports.Verify(r => r.SaveAiAnalysisAsync(reportId, target,
            It.Is<ReportAiAnalysisData>(assessment => assessment.SufficientEvidence == !isSos
                && assessment.Recommendation == (isSos ? "review" : "reject")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "UT292_27_CreateAsync_CreateComment_FinalizesCredibilityUsageAndAssessesSavedReport")]
    [DataRow(true, DisplayName = "UT292_28_CreateAsync_CreateComment_FinalizesCredibilityUsageAndAssessesSavedReport")]
    public async Task CreateComment_FinalizesCredibilityUsageAndAssessesSavedReport(bool finalizationFails)
    {
        // Arrange: Chuẩn bị hạn mức đã được giữ chỗ, có thể lỗi lúc chốt.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống giữ báo cáo chờ duyệt và chỉ chốt lượt một lần.
        PublishedComment();
        VisibleTarget("checkpoint");
        AllowCreate("comment");

        var requestId = Guid.NewGuid();
        var key = requestId.ToString("N");
        var access = new Mock<ICredibilityAccessService>();
        access.Setup(service => service.CheckAndReserveUsageAsync(_userId, CredibilityFeatureCodes.ReportCreate,
                key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CredibilityAccessLease(new CredibilityAccessDecision(
                CredibilityFeatureCodes.ReportCreate, true, CredibilityAccessModes.Allow, 100, 50,
                CredibilityLevel.Excellent, "Available"), key, true));
        if (finalizationFails)
            access.Setup(service => service.CompleteUsageAsync(_userId, CredibilityFeatureCodes.ReportCreate,
                key, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException());

        var moderation = new Mock<IReportModerationClient>();
        moderation.SetupGet(client => client.IsEnabled).Returns(true);
        moderation.Setup(client => client.AnalyzeAsync("Reason", null, CommentForModeration, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportModerationAssessment(60, 0.8m, false, "Assessment", "model"));

        var report = await Service(moderation: moderation.Object, credibilityAccess: access.Object)
            .CreateAsync(_userId, new("comment", _targetId, "Reason") { ClientRequestId = requestId }, default);

        Assert.AreEqual("pending", report.Status);
        access.Verify(service => service.CompleteUsageAsync(_userId, CredibilityFeatureCodes.ReportCreate,
            key, It.IsAny<CancellationToken>()), Times.Once);
        access.Verify(service => service.ReleaseUsageAsync(_userId, CredibilityFeatureCodes.ReportCreate,
            key, It.IsAny<CancellationToken>()), Times.Never);
        moderation.Verify(client => client.AnalyzeAsync("Reason", null, CommentForModeration,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT293-01")]
    public async Task UT293_01_CreateCommentReportAsync_CreateComment_GeminiFailureLeavesCommittedReportPending()
    {
        // Arrange: Chuẩn bị dịch vụ phân tích báo lỗi HTTP.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống giữ báo cáo đã lưu ở trạng thái chờ.
        PublishedComment();
        VisibleTarget("checkpoint");
        AllowCreate("comment");
        var moderation = new Mock<IReportModerationClient>();
        moderation.SetupGet(client => client.IsEnabled).Returns(true);
        moderation.Setup(client => client.AnalyzeAsync("Reason", null, CommentForModeration, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException());

        var result = await Service(moderation: moderation.Object)
            .CreateCommentReportAsync(_userId, _targetId, "Reason", default);

        Assert.AreEqual("pending", result.Status);
        _reports.Verify(r => r.SaveAiAnalysisAsync(It.IsAny<Guid>(), It.IsAny<ReportModerationTarget>(),
            It.IsAny<ReportAiAnalysisData>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "UT292_33_CreateAsync_CreateSupporter_RequiresRescueEligibilityBeforeInsert")]
    [DataRow(true, DisplayName = "UT292_34_CreateAsync_CreateSupporter_RequiresRescueEligibilityBeforeInsert")]
    public async Task CreateSupporter_RequiresRescueEligibilityBeforeInsert(bool eligible)
    {
        // Arrange: Chuẩn bị đối tượng cứu hộ có hoặc không đủ điều kiện.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống chỉ ghi báo cáo khi có quyền báo cáo người hỗ trợ.
        var behaviorId = Guid.NewGuid();
        var behavior = new Mock<IViolationBehaviorRepository>();
        behavior.Setup(r => r.GetByIdAsync(behaviorId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ViolationBehavior { BehaviorId = behaviorId, BehaviorName = "Misconduct", IsActive = true });
        var request = new CreateReportRequest("supporter", _targetId, "Reason") { BehaviorId = behaviorId };
        var eligibility = _reports.Setup(r => r.ResolveSupporterReportTargetAsync(
            _userId, _targetId, _now.UtcDateTime, It.IsAny<CancellationToken>()));
        if (!eligible)
        {
            eligibility.ThrowsAsync(new InvalidOperationException("Wait three minutes."));
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => Service(behaviors: behavior.Object).CreateAsync(_userId, request, default));
            _reports.Verify(r => r.CreateWithBehaviorAsync(_userId, "supporter", _targetId, It.IsAny<string>(),
                It.IsAny<DateTime>(), behaviorId, null, It.IsAny<CancellationToken>()), Times.Never);
            return;
        }

        eligibility.ReturnsAsync(Guid.NewGuid());
        _reports.Setup(r => r.CreateWithBehaviorAsync(_userId, "supporter", _targetId, "Misconduct - Reason",
                _now.UtcDateTime, behaviorId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Report { ReportId = Guid.NewGuid(), Status = "pending" });
        var result = await Service(behaviors: behavior.Object).CreateAsync(_userId, request, default);
        Assert.AreEqual("supporter", result.TargetType);
        Assert.AreEqual(_targetId, result.TargetId);
        Assert.AreEqual("pending", result.Status);
    }

    [TestMethod]
    [TestCategory("UT292-01")]
    public async Task UT292_01_CreateAsync_OwnComment_RejectsSelfReport()
    {
        // Mục đích: xác minh CreateReport_OwnComment_RejectsSelfReport khi người tạo comment tự báo cáo.
        // Arrange: người tạo comment tự báo cáo. Act: tạo report. Assert: từ chối và không ghi dữ liệu.
        PublishedComment(_userId);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().CreateAsync(_userId,
            new("comment", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [TestCategory("UT292-02")]
    public async Task UT292_02_CreateAsync_UnpublishedComment_RejectsRequest()
    {
        // Mục đích: xác minh CreateReport_UnpublishedComment_RejectsRequest khi comment chưa công khai hoặc không tồn tại.
        // Arrange: comment chưa công khai hoặc không tồn tại. Act: tạo report. Assert: từ chối và không ghi dữ liệu.
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().CreateAsync(_userId,
            new("comment", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("pending", DisplayName = "UT292_40_CreateAsync_Create_InvisibleMapOrCommentParentRejected")]
    [DataRow("rejected", DisplayName = "UT292_41_CreateAsync_Create_InvisibleMapOrCommentParentRejected")]
    [DataRow("archived", DisplayName = "UT292_42_CreateAsync_Create_InvisibleMapOrCommentParentRejected")]
    public async Task Create_InvisibleMapOrCommentParentRejected(string status)
    {
        // Arrange: Chuẩn bị đối tượng bản đồ không còn hiển thị.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối cả báo cáo trực tiếp lẫn báo cáo bình luận.
        VisibleTarget("checkpoint", status); PublishedComment();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason"), default));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().CreateAsync(_userId,
            new("comment", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("sos_request", DisplayName = "UT292_19_CreateAsync_Create_UnsupportedTargetRejectedWithoutPersistence")]
    [DataRow("app_user", DisplayName = "UT292_20_CreateAsync_Create_UnsupportedTargetRejectedWithoutPersistence")]
    [DataRow("staff", DisplayName = "UT292_21_CreateAsync_Create_UnsupportedTargetRejectedWithoutPersistence")]
    [DataRow("", DisplayName = "UT292_22_CreateAsync_Create_UnsupportedTargetRejectedWithoutPersistence")]
    public async Task Create_UnsupportedTargetRejectedWithoutPersistence(string type)
    {
        // Arrange: Chuẩn bị loại đối tượng ngoài danh mục.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối trước khi lưu.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(_userId,
            new(type, _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow(0, DisplayName = "UT292_44_CreateAsync_Create_InvalidReasonRejected")]
    [DataRow(1001, DisplayName = "UT292_45_CreateAsync_Create_InvalidReasonRejected")]
    public async Task Create_InvalidReasonRejected(int length)
    {
        // Arrange: Chuẩn bị lý do rỗng hoặc dài quá giới hạn.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả lỗi đầu vào và không ghi báo cáo.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, new string('x', length)), default));
        AssertNoCreate();
    }

    [TestMethod]
    [TestCategory("UT292-48")]
    public async Task UT292_48_CreateAsync_Create_WhitespaceAndEmptyIdsRejected()
    {
        // Arrange: Chuẩn bị lý do chỉ có khoảng trắng hoặc mã định danh rỗng.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống trả đúng lỗi đầu vào hoặc lỗi quyền.
        var service = Service();
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(_userId,
            new("checkpoint", _targetId, "   "), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.CreateAsync(_userId,
            new("checkpoint", Guid.Empty, "Reason"), default));
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => service.CreateAsync(Guid.Empty,
            new("checkpoint", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("suspended", "Customer", DisplayName = "UT292_36_CreateAsync_Create_DisabledOrNonUserAccountRejected")]
    [DataRow("deleted", "Supporter", DisplayName = "UT292_37_CreateAsync_Create_DisabledOrNonUserAccountRejected")]
    [DataRow("active", "Administrator", DisplayName = "UT292_38_CreateAsync_Create_DisabledOrNonUserAccountRejected")]
    public async Task Create_DisabledOrNonUserAccountRejected(string status, string role)
    {
        // Arrange: Chuẩn bị tài khoản đã bị hạn chế, đã xóa hoặc là nhân viên.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối trước khi ghi báo cáo.
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => Service(status, role).CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [TestCategory("UT292-47")]
    public async Task UT292_47_CreateAsync_Create_AtomicDuplicateResultBecomesConflict()
    {
        // Arrange: Chuẩn bị kho dữ liệu từ chối ghi báo cáo trùng.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống báo lỗi xung đột.
        VisibleTarget("checkpoint");
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason"), default));
    }

    [TestMethod]
    [TestCategory("UT292-43")]
    public async Task UT292_43_CreateAsync_RestrictedAccount_IsLimitedToThreeReportsPerDay()
    {
        // Arrange: Chuẩn bị tài khoản hạn chế đã dùng đủ ba lượt mỗi ngày.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối lượt thứ tư.
        VisibleTarget("checkpoint");
        _reports.Setup(r => r.CountCreatedByReporterSinceAsync(
                _userId, _now.UtcDateTime.AddDays(-1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);

        var exception = await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            Service(credibilityScore: 49, policy: new CredibilityAccessPolicy()).CreateAsync(
                _userId, new("checkpoint", _targetId, "Reason"), default));

        Assert.AreEqual(CredibilityAccessErrorCodes.RateLimited, exception.Code);
        AssertNoCreate();
    }

    [TestMethod]
    [TestCategory("UT299-02")]
    public async Task UT299_02_GetSubmissionAccessAsync_RestrictedAccount_ReturnsRemainingDailyReviewedQuota()
    {
        // Arrange: Chuẩn bị tài khoản 49 điểm đã dùng hai lượt.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống còn một lượt và phải qua xét duyệt.
        _reports.Setup(r => r.CountCreatedByReporterSinceAsync(
                _userId, _now.UtcDateTime.AddDays(-1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var result = await Service(credibilityScore: 49, policy: new CredibilityAccessPolicy())
            .GetSubmissionAccessAsync(_userId, default);

        Assert.AreEqual(CredibilityAccessModes.LimitReview, result.AccessMode);
        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(3, result.Limit);
        Assert.AreEqual(2, result.Used);
        Assert.AreEqual(1, result.Remaining);
        Assert.AreEqual(1440, result.WindowMinutes);
        Assert.IsTrue(result.RequiresReview);
        Assert.IsTrue(result.SeriousSafetyReportsAlwaysAccepted);
    }

    [TestMethod]
    [TestCategory("UT299-01")]
    public async Task UT299_01_GetSubmissionAccessAsync_CriticalAccount_ReturnsReviewAndDailyRemainingQuota()
    {
        // Arrange: Chuẩn bị tài khoản 19 điểm đã dùng một lượt.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống còn một trong hai lượt và phải qua xét duyệt.
        _reports.Setup(r => r.CountCreatedByReporterSinceAsync(
                _userId, _now.UtcDateTime.AddDays(-1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await Service(credibilityScore: 19, policy: new CredibilityAccessPolicy())
            .GetSubmissionAccessAsync(_userId, default);

        Assert.AreEqual(CredibilityAccessModes.LimitReview, result.AccessMode);
        Assert.IsTrue(result.IsAllowed);
        Assert.AreEqual(2, result.Limit);
        Assert.AreEqual(1, result.Used);
        Assert.AreEqual(1, result.Remaining);
        Assert.AreEqual(1440, result.WindowMinutes);
        Assert.IsTrue(result.RequiresReview);
        Assert.IsTrue(result.SeriousSafetyReportsAlwaysAccepted);
    }

    [TestMethod]
    [TestCategory("UT292-09")]
    public async Task UT292_09_CreateAsync_CriticalAccount_IsAcceptedForManualReview()
    {
        // Arrange: Chuẩn bị tài khoản 19 điểm vẫn còn hạn mức.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống cho phép lưu dưới trạng thái chờ duyệt.
        VisibleTarget("checkpoint");
        AllowCreate("checkpoint");

        var result = await Service(credibilityScore: 19, policy: new CredibilityAccessPolicy())
            .CreateAsync(_userId, new("checkpoint", _targetId, "Reason"), default);

        Assert.AreEqual("pending", result.Status);
        _reports.Verify(r => r.CountCreatedByReporterSinceAsync(
            _userId, _now.UtcDateTime.AddDays(-1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT292-35")]
    public async Task UT292_35_CreateAsync_SeriousSosReport_BypassesCredibilityRateLimit()
    {
        // Arrange: Chuẩn bị người hỗ trợ đã tham gia SOS đã giải quyết.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống ghi báo cáo khẩn mà không truy vấn hạn mức.
        _sos.Setup(r => r.GetByRequestIdAsync(_targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest
            {
                SosRequestId = _targetId,
                Status = "resolved",
                TriggeredAt = _now.UtcDateTime.AddMinutes(-1),
                RescueRequests = [new RescueRequest { SupporterUserId = _userId, Status = "completed" }]
            });
        AllowCreate("sos");

        var result = await Service(userType: "Supporter", credibilityScore: 20,
                policy: new CredibilityAccessPolicy())
            .CreateAsync(_userId, new("sos", _targetId, "Reason"), default);

        Assert.AreEqual("pending", result.Status);
        _reports.Verify(r => r.CountCreatedByReporterSinceAsync(
            It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT294-01")]
    public async Task UT294_01_GetAsync_DefaultFilters_ReturnsStatusesAndTargetTypes()
    {
        // Mục đích: xác minh ViewReports_DefaultFilters_ReturnsStatusesAndTargetTypes khi hai report có trạng thái và target khác nhau.
        // Arrange: hai report có trạng thái và target khác nhau. Act: xem danh sách. Assert: trả đủ hai trạng thái và loại target tương ứng.
        var rows = new[] {
            new ReportListData(Guid.NewGuid(), null, null, null, _targetId, null, null,
                "Reason", "pending", _userId, "Reporter", _now.UtcDateTime, null, null, null),
            new ReportListData(Guid.NewGuid(), null, null, null, null, _targetId, null,
                "Reason", "valid", _userId, "Reporter", _now.UtcDateTime, null, null, null)
        };
        _reports.Setup(r => r.GetReportsAsync(null, null, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync((rows, 2));
        var result = await Service().GetAsync(new(), default);
        Assert.AreEqual(2, result.TotalCount);
        Assert.AreEqual(1, result.TotalPages);
        Assert.AreEqual("pending", result.Items[0].Status);
        Assert.AreEqual("valid", result.Items[1].Status);
        Assert.AreEqual("comment", result.Items[0].TargetType);
        Assert.AreEqual("app_user", result.Items[1].TargetType);
    }

    [TestMethod]
    [DataRow(0, 20, DisplayName = "UT294_03_GetAsync_List_InvalidPaginationRejected")]
    [DataRow(1, 0, DisplayName = "UT294_04_GetAsync_List_InvalidPaginationRejected")]
    [DataRow(1, 101, DisplayName = "UT294_05_GetAsync_List_InvalidPaginationRejected")]
    [DataRow(1000001, 20, DisplayName = "UT294_06_GetAsync_List_InvalidPaginationRejected")]
    public async Task List_InvalidPaginationRejected(int page, int size)
    {
        // Arrange: Chuẩn bị tham số phân trang vượt giới hạn.
        // Act: Gọi luồng ViewReports qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối trước khi đọc danh sách.
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetAsync(new(Page: page, PageSize: size), default));
        _reports.Verify(r => r.GetReportsAsync(It.IsAny<string?>(), It.IsAny<Guid?>(), It.IsAny<string?>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    // Thiết kế nghiệm thu: UTD-13.01-03.
    [TestCategory("UT294-02")]
    public async Task UT294_02_GetAsync_InvalidFilters_RejectsRequest()
    {
        // Mục đích: xác minh ViewReports_InvalidFilters_RejectsRequest khi status sai hoặc target ID không hợp lệ.
        // Arrange: status sai hoặc target ID không hợp lệ. Act: xem danh sách. Assert: từ chối bộ lọc sai.
        var service = Service();
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(Status: "resolved"), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(TargetType: "unknown"), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(TargetId: _targetId), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(TargetType: "checkpoint", TargetId: Guid.Empty), default));
    }

    [TestMethod]
    [DataRow("Customer", "completed", DisplayName = "UT292_29_CreateAsync_CreateSos_RejectsNonParticipatingReporters")]
    [DataRow("Supporter", "pending", DisplayName = "UT292_30_CreateAsync_CreateSos_RejectsNonParticipatingReporters")]
    [DataRow("Supporter", "declined", DisplayName = "UT292_31_CreateAsync_CreateSos_RejectsNonParticipatingReporters")]
    public async Task CreateSos_RejectsNonParticipatingReporters(string userType, string rescueStatus)
    {
        // Arrange: Chuẩn bị người gửi không có lượt cứu hộ đủ điều kiện.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối theo quyền và không lưu.
        _sos.Setup(r => r.GetByRequestIdAsync(_targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest { Status = "resolved", RescueRequests = new List<RescueRequest> {
                new() { SupporterUserId = _userId, Status = rescueStatus } } });
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => Service(userType: userType)
            .CreateAsync(_userId, new("sos", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("active", 14, false, DisplayName = "UT292_16_CreateAsync_CreateSos_RequiresResolvedOrFifteenMinutesSinceTriggered")]
    [DataRow("active", 15, true, DisplayName = "UT292_17_CreateAsync_CreateSos_RequiresResolvedOrFifteenMinutesSinceTriggered")]
    [DataRow("resolved", 1, true, DisplayName = "UT292_18_CreateAsync_CreateSos_RequiresResolvedOrFifteenMinutesSinceTriggered")]
    public async Task CreateSos_RequiresResolvedOrFifteenMinutesSinceTriggered(string status, int minutes, bool allowed)
    {
        // Arrange: Chuẩn bị SOS đang chạy ở phút 14 hoặc 15, hoặc đã giải quyết.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống chỉ cho phép khi đạt ngưỡng hoặc đã giải quyết.
        _sos.Setup(r => r.GetByRequestIdAsync(_targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest { SosRequestId = _targetId, Status = status, TriggeredAt = _now.UtcDateTime.AddMinutes(-minutes), RescueRequests = new List<RescueRequest> { new() { SupporterUserId = _userId, Status = "accepted" } } });
        AllowCreate("sos");
        if (allowed)
            Assert.AreEqual("sos", (await Service(userType: "Supporter").CreateAsync(_userId, new("sos", _targetId, "Reason"), default)).TargetType);
        else
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service(userType: "Supporter").CreateAsync(_userId, new("sos", _targetId, "Reason"), default));
            AssertNoCreate();
        }
    }

    [TestMethod]
    [TestCategory("UT292-46")]
    public async Task UT292_46_CreateAsync_Create_ImageCleanupWhenDuplicateReportRejected()
    {
        // Arrange: Chuẩn bị ảnh đã tải nhưng thao tác ghi báo cáo bị trùng.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống xóa ảnh một lần sau khi ghi thất bại.
        VisibleTarget("checkpoint");
        _images.Setup(i => i.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "photo.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://res.cloudinary.com/test/report.jpg");
        using var file = new MemoryStream([255, 216, 255, 217]);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason") { Image = file, ImageFileName = "photo.jpg", ImageContentType = "image/jpeg", ImageSizeBytes = 4 }, default));
        _images.Verify(i => i.DeleteAsync(It.IsAny<string>(), CancellationToken.None), Times.Once);
    }

    [TestMethod]
    [TestCategory("UT292-39")]
    public async Task UT292_39_CreateAsync_Create_ValidImageUrlIsPersisted()
    {
        // Arrange: Chuẩn bị ảnh JPEG có chữ ký hợp lệ.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống giữ ảnh và trả báo cáo chờ duyệt.
        VisibleTarget("checkpoint");
        const string url = "https://res.cloudinary.com/test/report.jpg";
        _images.Setup(i => i.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "photo.jpg", It.IsAny<CancellationToken>())).ReturnsAsync(url);
        _reports.Setup(r => r.CreateWithImageIfNoActiveReportAsync(_userId, "checkpoint", _targetId, "Reason", _now.UtcDateTime, url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Report { ReportId = Guid.NewGuid(), Status = "pending", CreatedAt = _now.UtcDateTime, ImageUrl = url });
        using var file = new MemoryStream([255, 216, 255, 217]);
        var result = await Service().CreateAsync(_userId, new("checkpoint", _targetId, "Reason")
            { Image = file, ImageFileName = "photo.jpg", ImageContentType = "image/jpeg", ImageSizeBytes = 4 }, default);
        Assert.AreEqual("pending", result.Status);
        _images.Verify(i => i.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT292-13")]
    public async Task UT292_13_CreateAsync_Create_InvalidImageRejectedBeforeUpload()
    {
        // Arrange: Chuẩn bị tệp khai là JPEG nhưng chữ ký sai.
        // Act: Gọi luồng CreateReport qua dịch vụ với dữ liệu của ca.
        // Assert: Xác minh hệ thống từ chối trước khi tải hoặc lưu.
        VisibleTarget("checkpoint");
        using var file = new MemoryStream([1, 2, 3, 4]);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason") { Image = file, ImageFileName = "photo.jpg", ImageContentType = "image/jpeg", ImageSizeBytes = 4 }, default));
        _images.Verify(i => i.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        AssertNoCreate();
    }

    private void AssertNoCreate() => _reports.Verify(r => r.CreateIfNoActiveReportAsync(It.IsAny<Guid>(),
        It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTime>(),
        It.IsAny<CancellationToken>()), Times.Never);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
