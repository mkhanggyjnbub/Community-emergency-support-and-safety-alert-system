using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OData;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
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
        services.AddControllers()
            .ConfigureApiBehaviorOptions(ApiBehaviorConfiguration.Configure)
            .AddOData(options =>
                options.Select().Filter().OrderBy().SetMaxTop(100).Count().Expand()
            );
        services.AddSignalR();
        services.AddSingleton<INotificationRealtimePublisher, NotificationRealtimePublisher>();
        services.AddSingleton<ILiveLocationRealtimePublisher, LiveLocationRealtimePublisher>();

        var jwtOptions = ReadJwtOptions(configuration);
        services.AddSingleton<IOptions<JwtOptions>>(Options.Create(jwtOptions));
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtOptions.Key)),
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = ClaimTypes.NameIdentifier,
                    RoleClaimType = ClaimTypes.Role
                };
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

        services.AddAuthorization();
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

    private static JwtOptions ReadJwtOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection(JwtOptions.SectionName);
        var key = section[nameof(JwtOptions.Key)] ?? string.Empty;
        var issuer = section[nameof(JwtOptions.Issuer)] ?? string.Empty;
        var audience = section[nameof(JwtOptions.Audience)] ?? string.Empty;
        var expireMinutesValue = section[nameof(JwtOptions.ExpireMinutes)] ?? "15";

        if (Encoding.UTF8.GetByteCount(key) < JwtOptions.MinimumKeyLengthBytes)
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.Key)} must contain at least {JwtOptions.MinimumKeyLengthBytes} bytes.");
        if (string.IsNullOrWhiteSpace(issuer))
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.Issuer)} is required.");
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.Audience)} is required.");
        if (!int.TryParse(expireMinutesValue, out var expireMinutes) || expireMinutes is < 1 or > 120)
            throw new InvalidOperationException(
                $"{JwtOptions.SectionName}:{nameof(JwtOptions.ExpireMinutes)} must be between 1 and 120.");

        return new JwtOptions
        {
            Key = key,
            Issuer = issuer,
            Audience = audience,
            ExpireMinutes = expireMinutes
        };
    }
}
