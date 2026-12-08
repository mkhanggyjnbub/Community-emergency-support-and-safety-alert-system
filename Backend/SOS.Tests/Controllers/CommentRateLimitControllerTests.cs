using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Policies.Credibility;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class CommentRateLimitControllerTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _targetId = Guid.NewGuid();
    private readonly Mock<ICommentService> _comments = new();
    private readonly Mock<ICredibilityAccessService> _access = new();

    [TestInitialize]
    public void Initialize()
    {
        _access
            .Setup(item => item.CheckAndReserveUsageAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, string featureCode, string requestId, CancellationToken _) =>
                new CredibilityAccessLease(
                    new CredibilityAccessDecision(
                        featureCode, true, CredibilityAccessModes.Allow, 100, 50,
                        CredibilityLevel.Excellent, "This feature is available."),
                    requestId,
                    false));
    }

    // Chức năng: tạo bình luận qua API. Arrange: người dùng đủ điểm uy tín và service trả bình luận.
    // Act: gọi POST tạo bình luận. Assert: controller kiểm tra và dự trữ lượt sử dụng đúng một lần.
    [TestMethod]
    [TestCategory("UT169-01")]
    public async Task UT169_01_Create_EligibleCredibility_ReservesUsageBeforeCreating()
    {
        _comments
            .Setup(item => item.CreateAsync(
                _userId,
                It.IsAny<CreateCommentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommentResponse(
                Guid.NewGuid(), "checkpoint", _targetId, null, "Comment",
                new CommentAuthorResponse(_userId, "Customer", null, "Customer"),
                DateTime.UtcNow, DateTime.UtcNow, false, true, 0, 10));

        await Controller().Create(
            new CreateCommentRequest("checkpoint", _targetId, "Comment"),
            default);

        _access.Verify(item => item.CheckAndReserveUsageAsync(
            _userId,
            CredibilityFeatureCodes.CommentCreate,
            It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // Chức năng: tạo bình luận qua API. Arrange: điểm uy tín không đạt yêu cầu.
    // Act: gọi POST tạo bình luận. Assert: trả lỗi quyền truy cập và không gọi service lưu bình luận.
    [TestMethod]
    [TestCategory("UT169-02")]
    public async Task UT169_02_Create_CredibilityDenied_RejectsWithoutPersisting()
    {
        var decision = new CredibilityAccessDecision(
            CredibilityFeatureCodes.CommentCreate,
            false,
            CredibilityAccessModes.Deny,
            49,
            50,
            CredibilityLevel.Restricted,
            "This feature requires a credibility score of at least 50.");
        _access
            .Setup(item => item.CheckAndReserveUsageAsync(
                _userId,
                CredibilityFeatureCodes.CommentCreate,
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CredibilityAccessException(
                CredibilityAccessErrorCodes.FeatureRestricted,
                decision));

        await Assert.ThrowsExactlyAsync<CredibilityAccessException>(() =>
            Controller().Create(
                new CreateCommentRequest("checkpoint", _targetId, "Comment"),
                default));

        _comments.Verify(item => item.CreateAsync(
            It.IsAny<Guid>(),
            It.IsAny<CreateCommentRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Chức năng: trả lỗi giới hạn bình luận. Arrange: service yêu cầu chờ 30 giây.
    // Act: gọi POST. Assert: body 429 và header Retry-After cùng ghi 30 giây.
    [TestMethod]
    [TestCategory("UT169-03")]
    public Task UT169_03_Create_ThirtySecondRateLimit_ReturnsMatchingBodyAndHeader() =>
        AssertRateLimitedResponseAsync(30, "seconds");

    // Chức năng: trả lỗi giới hạn bình luận. Arrange: service yêu cầu chờ 2 giây.
    // Act: gọi POST. Assert: body 429 và header Retry-After cùng ghi 2 giây với đơn vị số nhiều.
    [TestMethod]
    [TestCategory("UT169-04")]
    public Task UT169_04_Create_TwoSecondRateLimit_ReturnsPluralBodyAndHeader() =>
        AssertRateLimitedResponseAsync(2, "seconds");

    // Chức năng: trả lỗi giới hạn bình luận. Arrange: service yêu cầu chờ 1 giây.
    // Act: gọi POST. Assert: body 429 và header Retry-After cùng ghi 1 giây với đơn vị số ít.
    [TestMethod]
    [TestCategory("UT169-05")]
    public Task UT169_05_Create_OneSecondRateLimit_ReturnsSingularBodyAndHeader() =>
        AssertRateLimitedResponseAsync(1, "second");

    private async Task AssertRateLimitedResponseAsync(int seconds, string unit)
    {
        _comments
            .Setup(item => item.CreateAsync(
                _userId,
                It.IsAny<CreateCommentRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CommentRateLimitExceededException(seconds));
        var controller = Controller();

        var result = await controller.Create(
            new CreateCommentRequest("checkpoint", _targetId, "Comment"),
            default);

        var response = result.Result as ObjectResult;
        Assert.IsNotNull(response);
        Assert.AreEqual(StatusCodes.Status429TooManyRequests, response.StatusCode);
        var body = response.Value as CommentCreateErrorResponse;
        Assert.IsNotNull(body);
        Assert.AreEqual("COMMENT_RATE_LIMIT_EXCEEDED", body.Code);
        Assert.AreEqual(seconds, body.RetryAfterSeconds);
        Assert.AreEqual($"You are posting comments too quickly. Please try again in {seconds} {unit}.", body.Message);
        Assert.AreEqual(seconds.ToString(), controller.Response.Headers.RetryAfter.ToString());
    }

    // Chức năng: trả lỗi bình luận trùng. Arrange: service ném DuplicateCommentException.
    // Act: gọi POST trên vùng nguy hiểm. Assert: trả 409 với mã DUPLICATE_COMMENT ổn định.
    [TestMethod]
    [TestCategory("UT169-06")]
    public async Task UT169_06_Create_DuplicateContent_ReturnsStableConflictCode()
    {
        _comments
            .Setup(item => item.CreateAsync(
                _userId,
                It.IsAny<CreateCommentRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DuplicateCommentException());

        var result = await Controller().Create(
            new CreateCommentRequest("danger_zone", _targetId, "Comment"),
            default);

        var response = result.Result as ConflictObjectResult;
        Assert.IsNotNull(response);
        var body = response.Value as CommentCreateErrorResponse;
        Assert.IsNotNull(body);
        Assert.AreEqual("DUPLICATE_COMMENT", body.Code);
        Assert.IsNull(body.RetryAfterSeconds);
    }

    // Chức năng: xử lý lỗi quota khi Redis ngừng hoạt động. Arrange: service báo không thể xác nhận hạn mức.
    // Act: gọi POST. Assert: trả 503 với mã COMMENT_RATE_LIMIT_UNAVAILABLE.
    [TestMethod]
    [TestCategory("UT169-07")]
    public async Task UT169_07_Create_RateLimitUnavailable_ReturnsStableServiceError()
    {
        _comments.Setup(item => item.CreateAsync(
                _userId, It.IsAny<CreateCommentRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CommentRateLimitUnavailableException());

        var result = await Controller().Create(
            new CreateCommentRequest("checkpoint", _targetId, "Comment"), default);

        var response = result.Result as ObjectResult;
        Assert.IsNotNull(response);
        Assert.AreEqual(StatusCodes.Status503ServiceUnavailable, response.StatusCode);
        var body = response.Value as CommentCreateErrorResponse;
        Assert.IsNotNull(body);
        Assert.AreEqual("COMMENT_RATE_LIMIT_UNAVAILABLE", body.Code);
        Assert.AreEqual("Comment creation is temporarily unavailable. Please try again later.", body.Message);
    }

    private CommentsController Controller()
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, _userId.ToString()),
                new Claim(ClaimTypes.Role, "Customer"),
                new Claim(AuthConstants.LoginTypeClaim, AuthConstants.UserLoginType)
            ],
            "Test");
        return new CommentsController(
            _comments.Object,
            Mock.Of<IReportService>(),
            _access.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            }
        };
    }
}
