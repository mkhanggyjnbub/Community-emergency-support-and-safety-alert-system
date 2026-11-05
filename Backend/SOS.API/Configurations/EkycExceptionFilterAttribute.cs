using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SOS.DAL.ExternalServices.Ekyc;
using SOS.Shared.Responses;
namespace SOS.API.Configurations;
public sealed class EkycExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not (EkycStateException or UnauthorizedAccessException or ArgumentException or KeyNotFoundException)) return;
        context.Result = new ObjectResult(ApiResponse<object>.Fail(context.Exception.Message)) {
            StatusCode = context.Exception switch { UnauthorizedAccessException => 403, ArgumentException => 400, KeyNotFoundException => 404, _ => 409 } };
        context.ExceptionHandled = true;
    }
}
