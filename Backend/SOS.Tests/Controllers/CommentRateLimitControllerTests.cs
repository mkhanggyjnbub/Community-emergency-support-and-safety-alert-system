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
            .Setup(item => item.EnsureAllowedAsync(
                It.IsAny<Guid>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    [TestMethod]
    public async Task Create_ChecksCurrentCredibilityBeforeCreatingComment()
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

        _access.Verify(item => item.EnsureAllowedAsync(
            _userId,
            CredibilityFeatureCodes.CommentCreate,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task Create_WhenCredibilityDenied_DoesNotCreateComment()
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
            .Setup(item => item.EnsureAllowedAsync(
                _userId,
                CredibilityFeatureCodes.CommentCreate,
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

    [TestMethod]
    public async Task Create_RateLimited_ReturnsStableBodyAndRetryAfterHeader()
    {
        _comments
            .Setup(item => item.CreateAsync(
                _userId,
                It.IsAny<CreateCommentRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CommentRateLimitExceededException(43));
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
        Assert.AreEqual(43, body.RetryAfterSeconds);
        Assert.AreEqual("43", controller.Response.Headers.RetryAfter.ToString());
    }

    [TestMethod]
    public async Task Create_Duplicate_ReturnsConflictWithStableCode()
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
