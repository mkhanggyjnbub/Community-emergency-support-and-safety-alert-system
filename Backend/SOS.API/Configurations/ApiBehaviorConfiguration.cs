using Microsoft.AspNetCore.Mvc;
using SOS.Shared.Responses;

namespace SOS.API.Configurations;

public static class ApiBehaviorConfiguration
{
    /// <summary>
    /// Returns model-binding failures (malformed JSON, missing fields) in the shared
    /// <see cref="ApiResponse{T}"/> envelope instead of ProblemDetails.
    /// </summary>
    public static void Configure(ApiBehaviorOptions options)
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState.Values
                .SelectMany(entry => entry.Errors)
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "The request body is invalid."
                    : error.ErrorMessage)
                .Distinct()
                .ToArray();

            return new BadRequestObjectResult(ApiResponse<object>.Fail(
                errors.FirstOrDefault() ?? "The request is invalid.",
                errors));
        };
    }
}
