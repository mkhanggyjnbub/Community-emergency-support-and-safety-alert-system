using System.Text.Json;
using SOS.BLL.Exceptions;
using SOS.Shared.Exceptions;
using SOS.Shared.Responses;

namespace SOS.API.Middleware;

/// <summary>
/// Maps business exceptions to HTTP status codes and the shared <see cref="ApiResponse{T}"/> envelope
/// so controllers stay free of try/catch blocks.
/// </summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected; there is nobody to respond to.
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted) throw;

            var (statusCode, response) = Map(exception);
            if (statusCode >= StatusCodes.Status500InternalServerError)
                logger.LogError(exception, "Unhandled exception while processing {Path}.", context.Request.Path);

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            var retryAfterSeconds = exception switch
            {
                AuthRateLimitException rateLimit => rateLimit.RetryAfterSeconds,
                RegistrationEmailUnavailableException delivery => delivery.RetryAfterSeconds,
                EvidenceRecoveryEmailUnavailableException delivery => delivery.RetryAfterSeconds,
                PasswordResetEmailUnavailableException delivery => delivery.RetryAfterSeconds,
                EvidenceRateLimitException rateLimit => rateLimit.RetryAfterSeconds,
                MapSubmissionLimitException rateLimit => rateLimit.RetryAfterSeconds,
                _ => (int?)null
            };
            if (retryAfterSeconds is not null)
                context.Response.Headers.RetryAfter = retryAfterSeconds.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
        }
    }

    internal static (int StatusCode, ApiResponse<object> Response) Map(Exception exception) =>
        exception switch
        {
            RegistrationEmailUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message)),
            EvidenceRecoveryEmailUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message)),
            EvidenceAccessEmailUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message)),
            PasswordResetEmailUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message)),
            AuthRateLimitException => (
                StatusCodes.Status429TooManyRequests,
                ApiResponse<object>.Fail(exception.Message)),
            EvidenceRateLimitException => (
                StatusCodes.Status429TooManyRequests,
                ApiResponse<object>.Fail(exception.Message)),
            MapSubmissionLimitException => (
                StatusCodes.Status429TooManyRequests,
                ApiResponse<object>.Fail(exception.Message)),
            ExpiredPasswordResetException => (
                StatusCodes.Status410Gone,
                ApiResponse<object>.Fail(exception.Message)),
            ProfileStorageUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message)),
            ExternalServiceUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                ApiResponse<object>.Fail(exception.Message)),
            RequestValidationException validation => (
                StatusCodes.Status400BadRequest,
                ApiResponse<object>.Fail(validation.Message, [.. validation.Errors])),
            AuthenticationFailedException or InvalidAuthTokenException => (
                StatusCodes.Status401Unauthorized,
                ApiResponse<object>.Fail(exception.Message)),
            LoginAccessDeniedException or AccountDisabledException => (
                StatusCodes.Status403Forbidden,
                ApiResponse<object>.Fail(exception.Message)),
            ForbiddenException => (
                StatusCodes.Status403Forbidden,
                ApiResponse<object>.Fail(exception.Message)),
            KeyNotFoundException => (
                StatusCodes.Status404NotFound,
                ApiResponse<object>.Fail(exception.Message)),
            ConflictException => (
                StatusCodes.Status409Conflict,
                ApiResponse<object>.Fail(exception.Message)),
            _ => (
                StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("An unexpected error occurred."))
        };
}
