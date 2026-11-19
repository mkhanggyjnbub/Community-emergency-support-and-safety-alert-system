using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SOS.API.Controllers;
using SOS.BLL.DTOs.Comments;
using SOS.BLL.Exceptions;
using SOS.BLL.Services.Interfaces;
using SOS.Shared.Constants;

namespace SOS.Tests.Controllers;

[TestClass]
public sealed class CommentRateLimitControllerTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _targetId = Guid.NewGuid();
    private readonly Mock<ICommentService> _comments = new();

    [TestMethod]
    [DataRow(30, "seconds")]
    [DataRow(2, "seconds")]
    [DataRow(1, "second")]
    public async Task Create_RateLimited_ReturnsStableBodyAndRetryAfterHeader(int seconds, string unit)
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

    [TestMethod]
    public async Task Create_RedisUnavailable_ReturnsStableServiceUnavailableBody()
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
        return new CommentsController(_comments.Object, Mock.Of<IReportService>())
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
