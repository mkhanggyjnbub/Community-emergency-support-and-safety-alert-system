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
    [DataRow("checkpoint")]
    [DataRow("dangerous_route")]
    public async Task CreateAsync_ForOwnMapItem_RejectsReport(string targetType)
    {
        _comments.Setup(r => r.FindTargetAsync(targetType, _targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentTargetData(targetType, _targetId, "approved", OwnerUserId: _userId));

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            Service().CreateAsync(_userId, new(targetType, _targetId, "Reason"), default));

        Assert.AreEqual("You cannot report a map item you created.", error.Message);
    }

    [TestMethod]
    public async Task CreateAsync_ForOwnSos_RejectsReport()
    {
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
    [DataRow("checkpoint")]
    [DataRow("dangerous_route")]
    [DataRow("danger_zone")]
    public async Task Create_PublicMapTarget_TrimsReasonAndUsesServerTime(string type)
    {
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
    public async Task CreateComment_LegacyEndpointSharesValidationAndPersistence()
    {
        PublishedComment(); VisibleTarget("checkpoint"); AllowCreate("comment");
        var result = await Service().CreateCommentReportAsync(_userId, _targetId, "Reason", default);
        Assert.AreEqual(_targetId, result.CommentId);
        _reports.Verify(r => r.CreateIfNoActiveReportAsync(_userId, "comment", _targetId, "Reason",
            _now.UtcDateTime, It.IsAny<CancellationToken>()), Times.Once);
        _reports.Verify(r => r.CreateCommentReportAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(),
            It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow(100d, true, "confirm", "pending")]
    [DataRow(95d, true, "confirm", "pending")]
    [DataRow(94.9d, true, "review", "pending")]
    [DataRow(50d, true, "review", "pending")]
    [DataRow(49.9d, true, "reject", "invalid")]
    [DataRow(0d, false, "review", "pending")]
    public async Task CreateComment_AssessesOnceAfterInsert(double score, bool sufficient,
        string recommendation, string status)
    {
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
    [DataRow("checkpoint")]
    [DataRow("dangerous_route")]
    [DataRow("danger_zone")]
    [DataRow("sos")]
    public async Task Create_AssessesMapOrSosReportWithTargetSpecificEvidence(string type)
    {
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
    [DataRow(false)]
    [DataRow(true)]
    public async Task CreateComment_FinalizesCredibilityUsageAndAssessesSavedReport(bool finalizationFails)
    {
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
    public async Task CreateComment_GeminiFailureLeavesCommittedReportPending()
    {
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
    [DataRow(false)]
    [DataRow(true)]
    public async Task CreateSupporter_RequiresRescueEligibilityBeforeInsert(bool eligible)
    {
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
    public async Task CreateComment_SelfReportRejected()
    {
        PublishedComment(_userId);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().CreateAsync(_userId,
            new("comment", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    public async Task CreateComment_UnpublishedOrMissingRejected()
    {
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().CreateAsync(_userId,
            new("comment", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("pending")]
    [DataRow("rejected")]
    [DataRow("archived")]
    public async Task Create_InvisibleMapOrCommentParentRejected(string status)
    {
        VisibleTarget("checkpoint", status); PublishedComment();
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason"), default));
        await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => Service().CreateAsync(_userId,
            new("comment", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("sos_request")]
    [DataRow("app_user")]
    [DataRow("staff")]
    [DataRow("")]
    public async Task Create_UnsupportedTargetRejectedWithoutPersistence(string type)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(_userId,
            new(type, _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1001)]
    public async Task Create_InvalidReasonRejected(int length)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, new string('x', length)), default));
        AssertNoCreate();
    }

    [TestMethod]
    public async Task Create_WhitespaceAndEmptyIdsRejected()
    {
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
    [DataRow("suspended", "Customer")]
    [DataRow("deleted", "Supporter")]
    [DataRow("active", "Administrator")]
    public async Task Create_DisabledOrNonUserAccountRejected(string status, string role)
    {
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => Service(status, role).CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    public async Task Create_AtomicDuplicateResultBecomesConflict()
    {
        VisibleTarget("checkpoint");
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason"), default));
    }

    [TestMethod]
    public async Task Create_RestrictedAccount_IsLimitedToThreeReportsPerDay()
    {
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
    public async Task SubmissionAccess_RestrictedAccount_ReturnsRemainingDailyReviewedQuota()
    {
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
    public async Task SubmissionAccess_CriticalAccount_ReturnsReviewAndDailyRemainingQuota()
    {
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
    public async Task Create_CriticalAccount_IsAcceptedForManualReview()
    {
        VisibleTarget("checkpoint");
        AllowCreate("checkpoint");

        var result = await Service(credibilityScore: 19, policy: new CredibilityAccessPolicy())
            .CreateAsync(_userId, new("checkpoint", _targetId, "Reason"), default);

        Assert.AreEqual("pending", result.Status);
        _reports.Verify(r => r.CountCreatedByReporterSinceAsync(
            _userId, _now.UtcDateTime.AddDays(-1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task Create_SeriousSosReport_BypassesCredibilityRateLimit()
    {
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
    [TestCategory("UT158-C01")]
    public async Task List_ReturnsAllStatusesByDefaultAndMapsLegacyTargets()
    {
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
        Assert.AreEqual("comment", result.Items[0].TargetType);
        Assert.AreEqual("app_user", result.Items[1].TargetType);
    }

    [TestMethod]
    [DataRow(0, 20)]
    [DataRow(1, 0)]
    [DataRow(1, 101)]
    [DataRow(1000001, 20)]
    public async Task List_InvalidPaginationRejected(int page, int size)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service().GetAsync(new(Page: page, PageSize: size), default));
        _reports.Verify(r => r.GetReportsAsync(It.IsAny<string?>(), It.IsAny<Guid?>(), It.IsAny<string?>(),
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [TestCategory("UT158-C02")]
    public async Task List_InvalidStatusOrTargetFilterRejected()
    {
        var service = Service();
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(Status: "resolved"), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(TargetId: _targetId), default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.GetAsync(new(TargetType: "checkpoint", TargetId: Guid.Empty), default));
    }

    [TestMethod]
    [DataRow("Customer", "completed")]
    [DataRow("Supporter", "pending")]
    [DataRow("Supporter", "declined")]
    public async Task CreateSos_RejectsNonParticipatingReporters(string userType, string rescueStatus)
    {
        _sos.Setup(r => r.GetByRequestIdAsync(_targetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SosRequest { Status = "resolved", RescueRequests = new List<RescueRequest> {
                new() { SupporterUserId = _userId, Status = rescueStatus } } });
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => Service(userType: userType)
            .CreateAsync(_userId, new("sos", _targetId, "Reason"), default));
        AssertNoCreate();
    }

    [TestMethod]
    [DataRow("active", 14, false)]
    [DataRow("active", 15, true)]
    [DataRow("resolved", 1, true)]
    public async Task CreateSos_RequiresResolvedOrFifteenMinutesSinceTriggered(string status, int minutes, bool allowed)
    {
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
    public async Task Create_ImageCleanupWhenDuplicateReportRejected()
    {
        VisibleTarget("checkpoint");
        _images.Setup(i => i.UploadAsync(It.IsAny<string>(), It.IsAny<Stream>(), "photo.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://res.cloudinary.com/test/report.jpg");
        using var file = new MemoryStream([255, 216, 255, 217]);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().CreateAsync(_userId,
            new("checkpoint", _targetId, "Reason") { Image = file, ImageFileName = "photo.jpg", ImageContentType = "image/jpeg", ImageSizeBytes = 4 }, default));
        _images.Verify(i => i.DeleteAsync(It.IsAny<string>(), CancellationToken.None), Times.Once);
    }

    [TestMethod]
    public async Task Create_ValidImageUrlIsPersisted()
    {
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
    public async Task Create_InvalidImageRejectedBeforeUpload()
    {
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
