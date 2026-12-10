using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOS.BLL.DTOs.Auth;
using SOS.BLL.DTOs.Account;
using SOS.BLL.Services.Implementations;
using SOS.BLL.Services.Interfaces;
using SOS.BLL.Validators;
using SOS.BLL.BackgroundJobs;
using SOS.BLL.Options;
using SOS.BLL.Policies.Credibility;
using SOS.DAL.Extensions;

namespace SOS.BLL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBusinessLogic(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDataAccess(configuration);
        services.AddMemoryCache();
        services
            .AddOptions<CommentRateLimitOptions>()
            .Bind(configuration.GetSection(CommentRateLimitOptions.SectionName))
            .Validate(options => options.CooldownSeconds is >= 1 and <= 30,
                "CommentRateLimit:CooldownSeconds must be between 1 and 30.")
            .Validate(options => options.ShortTermLimit > 0 && options.ShortTermWindowSeconds > 0,
                "CommentRateLimit short-term values must be positive.")
            .Validate(options => options.DailyLimit > 0 && options.DailyWindowSeconds > 0 &&
                options.PerTargetLimit > 0 && options.PerTargetWindowSeconds > 0,
                "CommentRateLimit daily and per-target values must be positive.")
            .Validate(options => options.MaxRetryAfterSeconds >= options.CooldownSeconds && options.MaxRetryAfterSeconds <= 30,
                "CommentRateLimit:MaxRetryAfterSeconds must cover the cooldown and cannot exceed 30.")
            .Validate(options => options.DuplicateWindowSeconds > 0,
                "CommentRateLimit:DuplicateWindowSeconds must be positive.")
            .ValidateOnStart();
        services.AddOptions<MapSubmissionLimitOptions>()
            .Bind(configuration.GetSection(MapSubmissionLimitOptions.SectionName))
            .Validate(
                options => options.MaxSubmissionsPerTypePerWindow > 0
                    && options.WindowHours > 0
                    && options.CooldownMinutes > 0
                    && options.MaxPendingPublicSubmissions > 0,
                "Map submission limits must all be greater than zero.")
            .ValidateOnStart();
        services.AddSingleton<IRequestValidator<LoginRequest>, LoginRequestValidator>();
        services.AddSingleton<IRequestValidator<RegisterRequest>, RegisterRequestValidator>();
        services.AddSingleton<IRequestValidator<VerifyOtpRequest>, VerifyOtpRequestValidator>();
        services.AddSingleton<IRequestValidator<ChangePasswordRequest>, ChangePasswordRequestValidator>();
        services.AddSingleton<IRequestValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IDeviceLoginChallengeStore, RedisDeviceLoginChallengeStore>();
        services.AddScoped<IUserService, UserService>();
        services.AddSingleton<IRequestValidator<AccountListRequest>, AccountListRequestValidator>();
        services.AddSingleton<IRequestValidator<CreateAccountRequest>, CreateAccountRequestValidator>();
        services.AddSingleton<IRequestValidator<UpdateAccountBasicInfoRequest>, UpdateAccountBasicInfoRequestValidator>();
        services.AddSingleton<IRequestValidator<UpdateAccountStatusRequest>, UpdateAccountStatusRequestValidator>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<ISystemLogService, SystemLogService>();
        services.AddScoped<ISosRequestService, SosRequestService>();
        services.AddScoped<ISupporterSearchService, SupporterSearchService>();
        services.AddScoped<ISupporterCoordinationService, SupporterCoordinationService>();
        services.AddScoped<ISupporterPresenceService, SupporterPresenceService>();
        services.AddScoped<ISosDispatchService, SosDispatchService>();
        services.AddScoped<IDispatcherRescueService, DispatcherRescueService>();
        services.AddHostedService<SosDispatchWorker>();
        services.AddScoped<ISafetyCircleService, SafetyCircleService>();
        services.AddScoped<ILiveLocationService, LiveLocationService>();
        services.AddScoped<IContactService, ContactService>();
        services.AddScoped<IRescueService, RescueService>();
        services.AddScoped<ISosCompletionService, SosCompletionService>();
        services.AddHostedService<SosCompletionConfirmationWorker>();
        services.AddScoped<IRescueArrivalService, RescueArrivalService>();
        services.AddScoped<IRouteRiskAnalysisService, RouteRiskAnalysisService>();
        services.AddScoped<ISafeRouteRecommendationService, SafeRouteRecommendationService>();
        services.AddScoped<IMapAiAnalysisService, MapAiAnalysisService>();
        services.AddScoped<IMapService, MapService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<INotificationService>(provider =>
            provider.GetRequiredService<NotificationService>());
        services.AddScoped<IMapModerationNotifier>(provider =>
            provider.GetRequiredService<NotificationService>());
        services.AddScoped<ICredibilitySupportNotifier>(provider =>
            provider.GetRequiredService<NotificationService>());
        services.AddScoped<ICredibilityService, CredibilityService>();
        services.AddScoped<ICredibilityLevelChangeService, CredibilityLevelChangeService>();
        services.AddSingleton<CredibilityAccessPolicy>();
        services.AddScoped<ICredibilityAccessService, CredibilityAccessService>();
        services.AddScoped<ICredibilityAccessRuleService, CredibilityAccessRuleService>();
        services.AddHostedService<FeatureUsageCleanupWorker>();
        services.AddHostedService<SupporterPointSuspensionWorker>();
        services.AddHostedService<AccountSuspensionWorker>();
        services.AddScoped<ISupporterPerformanceService, SupporterPerformanceService>();
        services.AddScoped<IViolationBehaviorService, ViolationBehaviorService>();
        services.AddScoped<IPenaltyService, PenaltyService>();
        services.AddScoped<IViolationEnforcementService, ViolationEnforcementService>();
        services.AddScoped<PenaltyAppealService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddSingleton<EkycJobQueue>();
        services.AddHostedService<EkycWorker>();
        services.AddScoped<IEkycService, EkycService>();
        services.AddScoped<ISupporterRegistrationService, SupporterRegistrationService>();
        services.AddScoped<IStatisticsService, StatisticsService>();
        services.AddScoped<IMapStatisticsService, MapStatisticsService>();
        services.AddSingleton<CommentRateLimitCompletionQueue>();
        services.AddSingleton<ICommentRateLimitCompletionQueue>(provider =>
            provider.GetRequiredService<CommentRateLimitCompletionQueue>());
        services.AddHostedService<CommentRateLimitCompletionWorker>();
        services.AddHostedService<CommentModerationRecoveryWorker>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<IEvidenceService, EvidenceService>();
        services.AddScoped<IEvidenceAccessService, EvidenceAccessService>();
        services.AddScoped<EvidencePinRecoveryService>();
        services.AddHostedService<EvidenceRetentionWorker>();
        services.AddHostedService<ScheduledNotificationWorker>();
        services.AddScoped<ISystemHealthService, SystemHealthService>();
        services.AddSingleton<IRequestValidator<SOS.BLL.DTOs.Profile.UpdateProfileRequest>, UpdateProfileRequestValidator>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<ISosProfileService, SosProfileService>();
        services.AddScoped<IMapCreatorProfileService, MapCreatorProfileService>();

        return services;
    }
}
