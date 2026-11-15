using Microsoft.AspNetCore.Mvc.Controllers;
using SOS.BLL.Services.Interfaces;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.DTOs.SystemLogs;
namespace SOS.API.Middleware;
/// <summary>Record unsuccessful/no-change operational requests without retaining payloads.</summary>
public sealed class SystemActivityMiddleware(RequestDelegate next, IServiceScopeFactory scopes, ILogger<SystemActivityMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var failed = false;
        try { await next(http); }
        catch { failed = true; throw; }
        finally {
            var action = http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
            var target = Target(action);
            if (target != null && http.Request.Method is "POST" or "PUT" or "PATCH" or "DELETE") {
                var actor = http.RequestServices.GetRequiredService<IActivityContextAccessor>().Current;
                if (action!.ControllerName == "Rescue" && http.Request.RouteValues.ContainsKey("sosRequestId")) target = ("sos_request","RESCUE");
                var routeKey = target.Value.Type switch { "checkpoint" => "checkpointId", "dangerous_route" => "routeId", "danger_zone" => "zoneId", "comment" => "commentId", "sos_request" => "sosRequestId", _ => "id" };
                Guid? entityId = http.Request.RouteValues.TryGetValue(routeKey,out var value) && Guid.TryParse(value?.ToString(),out var id) ? id : null;
                var code = $"{target.Value.Prefix}_{action!.ActionName.ToUpperInvariant()}_REQUEST";
                if (code.Length > 100) code = code[..100];
                var request = new RecordActivityRequest(actor.AppUserId,actor.StaffId,actor.RequestId ?? Guid.CreateVersion7(),code,target.Value.Type,entityId,failed && http.Response.StatusCode < 400 ? 500 : http.Response.StatusCode,http.Request.Method);
                try {
                    // A fresh scope avoids re-saving a failed business operation's tracked entities.
                    using var scope = scopes.CreateScope();
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await scope.ServiceProvider.GetRequiredService<ISystemLogService>().RecordRequestAsync(request,timeout.Token);
                } catch (Exception) {
                    // Storage may itself be unavailable. Keep the original response and expose a safe diagnostic.
                    logger.LogError("Could not persist operational request audit {RequestId} ({ActionCode}).",request.RequestId,request.ActionCode);
                }
            }
        }
    }
    internal static (string Type,string Prefix)? Target(ControllerActionDescriptor? action)
    {
        if (action == null) return null;
        return action.ControllerName switch {
            "SosRequest" => ("sos_request","SOS"),
            "Rescue" or "Supporters" or "SupportAssignments" => ("rescue_request","COORDINATION"),
            "Comments" => ("comment","COMMENT"),
            "Map" => MapTarget(action.AttributeRouteInfo?.Template ?? ""),
            _ => null
        };
    }
    private static (string,string)? MapTarget(string template) =>
        template.Contains("checkpoint",StringComparison.OrdinalIgnoreCase) ? ("checkpoint","CHECKPOINT") :
        template.Contains("dangerous-route",StringComparison.OrdinalIgnoreCase) ? ("dangerous_route","ROUTE") :
        template.Contains("danger-zone",StringComparison.OrdinalIgnoreCase) ? ("danger_zone","ZONE") : null;
}
