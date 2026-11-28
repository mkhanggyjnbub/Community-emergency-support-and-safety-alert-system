using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using SOS.API.Configurations;
using SOS.BLL.Extensions;
using SOS.BLL.Services.Interfaces;
using SOS.API.Hubs;
using SOS.Shared.Constants;
using SOS.Shared.Options;

namespace SOS.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPresentation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<SOS.DAL.Repositories.Interfaces.IReportAccessContext, HttpReportAccessContext>();
        services.AddScoped<SOS.DAL.Repositories.Interfaces.IActivityContextAccessor, HttpActivityContextAccessor>();
        services.AddControllers()
            .ConfigureApiBehaviorOptions(ApiBehaviorConfiguration.Configure)
            .AddOData(options =>
                options.Select().Filter().OrderBy().SetMaxTop(100).Count().Expand()
            );
        services.AddSignalR(options => options.AddFilter<SOS.API.Hubs.SafetyAlertSessionFilter>());
        services.AddSingleton<IAccountRealtimePublisher, AccountRealtimePublisher>();
        services.AddSingleton<IReportRealtimePublisher, ReportRealtimePublisher>();
        services.AddScoped<ReportChangeBuffer>();
        services.AddScoped<ReportSaveInterceptor>();
        services.AddScoped<ReportTransactionInterceptor>();
        services.AddScoped<AccountChangeBuffer>();
        services.AddScoped<AccountSaveInterceptor>();
        services.AddScoped<AccountTransactionInterceptor>();
        services.AddDbContext<SosDbContext>((provider, options) => options.AddInterceptors(
            provider.GetRequiredService<AccountSaveInterceptor>(),
            provider.GetRequiredService<AccountTransactionInterceptor>(),
            provider.GetRequiredService<ReportSaveInterceptor>(),
            provider.GetRequiredService<ReportTransactionInterceptor>()));
        services.AddSingleton<INotificationRealtimePublisher, NotificationRealtimePublisher>();
        services.AddSingleton<ISosRealtimePublisher, SosRealtimePublisher>();
        services.AddSingleton<ICredibilitySupportRealtimePublisher, CredibilitySupportRealtimePublisher>();
        services.AddSingleton<ILiveLocationRealtimePublisher, LiveLocationRealtimePublisher>();
        services.AddSingleton<ICheckpointRealtimePublisher, CheckpointRealtimePublisher>();
        services.AddSingleton<IDangerousRouteRealtimePublisher, DangerousRouteRealtimePublisher>();
        services.AddSingleton<IDangerZoneRealtimePublisher, DangerZoneRealtimePublisher>();
        services.AddSingleton<ICommentRealtimePublisher, CommentRealtimePublisher>();

        var jwtOptions = JwtConfiguration.ReadOptions(configuration);
        services.AddSingleton<IOptions<JwtOptions>>(Options.Create(jwtOptions));
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters =
                    JwtConfiguration.CreateTokenValidationParameters(jwtOptions);
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (context.Request.Path.StartsWithSegments("/hubs/safety-alerts") &&
                            !string.IsNullOrEmpty(context.Request.Query["access_token"]))
                        {
                            context.Token = context.Request.Query["access_token"];
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = ValidateLoginSessionAsync
                };
            });

        services.AddAuthorization(options => options.AddPolicy("StaffAccountManagement", policy =>
            policy.RequireAuthenticatedUser().RequireClaim(AuthConstants.LoginTypeClaim, AuthConstants.StaffLoginType)));
        services.AddAuthorization(options => options.AddPolicy("RequestEvidenceAccess", policy =>
            policy.RequireAuthenticatedUser()
                .RequireRole("Administrator")
                .RequireClaim(AuthConstants.LoginTypeClaim, AuthConstants.StaffLoginType)));
        services.AddRateLimiter(AuthRateLimitConfiguration.Configure);
        services.AddBusinessLogic(configuration);

        return services;
    }

    private static async Task ValidateLoginSessionAsync(TokenValidatedContext context)
    {
        var userIdValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.Principal?.FindFirstValue("sub");
        var loginType = context.Principal?.FindFirstValue(AuthConstants.LoginTypeClaim);
        var sessionIdValue = context.Principal?.FindFirstValue(AuthConstants.SessionIdClaim);

        if (!Guid.TryParse(userIdValue, out var userId)
            || userId == Guid.Empty
            || string.IsNullOrWhiteSpace(loginType)
            || !Guid.TryParse(sessionIdValue, out var sessionId)
            || sessionId == Guid.Empty)
        {
            context.Fail("The access token claims are invalid.");
            return;
        }

        var authService = context.HttpContext.RequestServices
            .GetRequiredService<IAuthService>();
        if (!await authService.IsAccessTokenActiveAsync(
                userId,
                loginType,
                sessionId,
                context.HttpContext.RequestAborted))
        {
            context.Fail("The access token is no longer active.");
        }
    }

}
