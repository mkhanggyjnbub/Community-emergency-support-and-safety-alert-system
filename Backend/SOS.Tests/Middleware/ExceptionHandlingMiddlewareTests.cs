using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SOS.API.Middleware;
using SOS.BLL.Exceptions;
using SOS.BLL.DTOs.Credibility;
using SOS.BLL.Policies.Credibility;

namespace SOS.Tests.Middleware;

[TestClass]
public sealed class ExceptionHandlingMiddlewareTests
{
    private static async Task<(int Status, JsonElement Body)> RunAsync(Exception exception)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw exception,
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var body = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, body.RootElement.Clone());
    }

    [TestMethod]
    public async Task WrongGoogleLoginDomain_Returns403WithAccessDeniedMessage()
    {
        var (status, body) = await RunAsync(new LoginAccessDeniedException());
        Assert.AreEqual(403, status);
        Assert.AreEqual("You do not have permission to access this application.", body.GetProperty("message").GetString());
    }

    [TestMethod]
    public async Task AvatarStorageFailure_Returns503WithSafeMessage() =>
        Assert.AreEqual(503, (await RunAsync(new ProfileStorageUnavailableException())).Status);

    [TestMethod]
    public async Task RegistrationDeliveryFailure_Returns503WithCooldownWithoutSmtpDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(_ => throw new RegistrationEmailUnavailableException(
            new InvalidOperationException("private SMTP configuration details")), NullLogger<ExceptionHandlingMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.AreEqual(503, context.Response.StatusCode);
        Assert.AreEqual("60", context.Response.Headers.RetryAfter.ToString());
        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.AreEqual("We couldn't send your verification email. Please try again shortly.", json.RootElement.GetProperty("message").GetString());
        Assert.IsFalse(json.RootElement.ToString().Contains("private SMTP"));
    }

    [TestMethod]
    public async Task PasswordResetDeliveryUnavailable_Returns503WithCooldown()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new PasswordResetEmailUnavailableException(),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.AreEqual(503, context.Response.StatusCode);
        Assert.AreEqual("60", context.Response.Headers.RetryAfter.ToString());
        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.AreEqual(
            "We couldn't send the password reset email. Please try again shortly.",
            json.RootElement.GetProperty("message").GetString());
    }

    [TestMethod]
    [TestCategory("UT140-C01")]
    public async Task ValidationException_Returns400WithAllErrors()
    {
        var (status, body) = await RunAsync(new RequestValidationException(["a", "b"]));

        Assert.AreEqual(400, status);
        Assert.IsFalse(body.GetProperty("success").GetBoolean());
        Assert.AreEqual(2, body.GetProperty("errors").GetArrayLength());
    }

    [TestMethod]
    public async Task AuthenticationFailed_Returns401WithoutLeakingDetail()
    {
        var (status, body) = await RunAsync(new AuthenticationFailedException());

        Assert.AreEqual(401, status);
        Assert.AreEqual("Invalid username or password.", body.GetProperty("message").GetString());
    }

    [TestMethod]
    public async Task ExpiredPasswordReset_Returns410() =>
        Assert.AreEqual(410, (await RunAsync(new ExpiredPasswordResetException())).Status);

    [TestMethod]
    public async Task AccountDisabled_Returns403() =>
        Assert.AreEqual(403, (await RunAsync(new AccountDisabledException())).Status);

    [TestMethod]
    public async Task CredibilityRestriction_ReturnsStructured403Contract()
    {
        var decision = new CredibilityAccessDecision(
            CredibilityFeatureCodes.CommentCreate,
            false,
            CredibilityAccessModes.Deny,
            35,
            50,
            CredibilityLevel.Restricted,
            "This feature requires a credibility score of at least 50.");

        var (status, body) = await RunAsync(new CredibilityAccessException(
            CredibilityAccessErrorCodes.FeatureRestricted,
            decision));

        Assert.AreEqual(StatusCodes.Status403Forbidden, status);
        Assert.IsFalse(body.GetProperty("success").GetBoolean());
        Assert.AreEqual("CREDIBILITY_FEATURE_RESTRICTED", body.GetProperty("code").GetString());
        Assert.AreEqual(decision.Message, body.GetProperty("message").GetString());
        var data = body.GetProperty("data");
        Assert.AreEqual("COMMENT_CREATE", data.GetProperty("featureCode").GetString());
        Assert.AreEqual(35, data.GetProperty("currentScore").GetInt32());
        Assert.AreEqual(50, data.GetProperty("requiredScore").GetInt32());
        Assert.AreEqual("Restricted", data.GetProperty("currentLevel").GetString());
        Assert.AreEqual("BLOCK", data.GetProperty("accessMode").GetString());
    }

    [TestMethod]
    public async Task Conflict_Returns409() =>
        Assert.AreEqual(409, (await RunAsync(new ConflictException("Email is already registered."))).Status);

    [TestMethod]
    public async Task RateLimit_Returns429WithRetryAfter()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(_ => throw new AuthRateLimitException(42),
            NullLogger<ExceptionHandlingMiddleware>.Instance);
        await middleware.InvokeAsync(context);
        Assert.AreEqual(429, context.Response.StatusCode);
        Assert.AreEqual("42", context.Response.Headers.RetryAfter.ToString());
    }

    [TestMethod]
    public async Task EvidenceRateLimit_Returns429WithRetryAfter()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new EvidenceRateLimitException(600),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.AreEqual(429, context.Response.StatusCode);
        Assert.AreEqual("600", context.Response.Headers.RetryAfter.ToString());
    }

    [TestMethod]
    public async Task MapSubmissionLimit_Returns429WithRetryAfter()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new MapSubmissionLimitException("Please wait before submitting again.", 300),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.AreEqual(429, context.Response.StatusCode);
        Assert.AreEqual("300", context.Response.Headers.RetryAfter.ToString());
        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.AreEqual(
            "Please wait before submitting again.",
            json.RootElement.GetProperty("message").GetString());
    }

    [TestMethod]
    [TestCategory("UT140-C01")]
    public async Task UnexpectedException_Returns500WithGenericMessage()
    {
        var (status, body) = await RunAsync(new InvalidOperationException("secret db detail"));

        Assert.AreEqual(500, status);
        Assert.AreEqual("An unexpected error occurred.", body.GetProperty("message").GetString());
    }
}
