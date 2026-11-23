using Microsoft.Extensions.DependencyInjection.Extensions;
using SOS.DAL.ExternalServices.Ekyc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.ExternalServices.Caching;
using SOS.DAL.ExternalServices.Cloudinary;
using SOS.DAL.ExternalServices.Implementations;
using SOS.DAL.ExternalServices.Interfaces;
using SOS.DAL.ExternalServices.Mapbox;
using SOS.DAL.ExternalServices.Gemini;
using SOS.DAL.ExternalServices.Options;
using SOS.DAL.ExternalServices.Security;
using SOS.DAL.Repositories.Implementations;
using SOS.DAL.Repositories.Interfaces;
using StackExchange.Redis;

namespace SOS.DAL.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataAccess(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<ISupporterCoordinationRepository, SupporterCoordinationRepository>();
        services.TryAddScoped<IActivityContextAccessor, BackgroundActivityContextAccessor>();
        services.AddScoped<ActivityLogInterceptor>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddDbContext<SosDbContext>((provider, options) =>
            options.AddInterceptors(provider.GetRequiredService<ActivityLogInterceptor>()).UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions => npgsqlOptions.UseNetTopologySuite()));

        services
            .AddOptions<CloudinaryOptions>()
            .Bind(configuration.GetSection(CloudinaryOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.CloudName), "Cloudinary:CloudName is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey), "Cloudinary:ApiKey is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiSecret), "Cloudinary:ApiSecret is required.")
            .Validate(options => options.UploadTimeoutSeconds is >= 5 and <= 60,
                "Cloudinary:UploadTimeoutSeconds must be between 5 and 60.")
            .ValidateOnStart();
        services.AddSingleton<IEvidenceFileStorage, CloudinaryEvidenceStorage>();
        services.AddSingleton<IDangerZoneImageStorage, CloudinaryDangerZoneImageStorage>();
        services.AddSingleton<IAvatarStorage, CloudinaryAvatarStorage>();
        services.AddSingleton<IReportImageStorage, CloudinaryReportImageStorage>();
        services.AddSingleton<IRescueCompletionImageStorage, CloudinaryRescueCompletionImageStorage>();
        services.AddHttpClient("CloudinaryEvidence");
        services.AddHttpClient("CloudinaryDangerZone");
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.Configure<GoogleAuthOptions>(configuration.GetSection("GoogleAuth"));
        services.AddSingleton<IGoogleIdentityVerifier, GoogleIdentityVerifier>();
        services.AddSingleton<IAccessTokenProvider, JwtAccessTokenProvider>();
        services
            .AddOptions<MapboxOptions>()
            .Bind(configuration.GetSection(MapboxOptions.SectionName))
            .Validate(
                options => options.RequestTimeoutSeconds is >= 1 and <= 15,
                "Mapbox:RequestTimeoutSeconds must be between 1 and 15.")
            .ValidateOnStart();
        services.AddSingleton<IMapProviderConfiguration, MapboxProviderConfiguration>();
        services.AddHttpClient<IMapPlacesClient, MapboxPlacesClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MapboxOptions>>().Value;
            client.BaseAddress = new Uri("https://api.mapbox.com/");
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });
        services.AddHttpClient<IMapDirectionsClient, MapboxDirectionsClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MapboxOptions>>().Value;
            client.BaseAddress = new Uri("https://api.mapbox.com/");
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });
        services
            .AddOptions<GeminiMapModerationOptions>()
            .Bind(configuration.GetSection(GeminiMapModerationOptions.SectionName))
            .Validate(
                options => !options.Enabled || !string.IsNullOrWhiteSpace(options.ApiKey),
                "GeminiMapModeration:ApiKey is required when AI moderation is enabled.")
            .Validate(
                options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _),
                "GeminiMapModeration:BaseUrl must be an absolute URL.")
            .Validate(
                options => options.RequestTimeoutSeconds is >= 5 and <= 60,
                "GeminiMapModeration:RequestTimeoutSeconds must be between 5 and 60.")
            .ValidateOnStart();
        services.AddHttpClient<IMapHazardAiClient, GeminiMapHazardClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeminiMapModerationOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });

        services.AddOptions<GeminiCommentModerationOptions>()
            .Bind(configuration.GetSection(GeminiCommentModerationOptions.SectionName))
            .Validate(options => options.RequestTimeoutSeconds is >= 1 and <= 60,
                "GeminiCommentModeration:RequestTimeoutSeconds must be between 1 and 60.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Model) && options.Model.Length <= 100
                && System.Text.RegularExpressions.Regex.IsMatch(options.Model, @"^gemini-[a-zA-Z0-9.\-]+$"),
                "GeminiCommentModeration:Model must be a Gemini model ID supporting structured JSON output.")
            .ValidateOnStart();
        services.AddHttpClient<ICommentModerationClient, GeminiCommentModerationClient>(client =>
        {
            client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
            client.Timeout = Timeout.InfiniteTimeSpan;
        }).RedactLoggedHeaders(["x-goog-api-key"]);

        services
            .AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .Validate(
                options => options.ConnectTimeoutMilliseconds is >= 100 and <= 5000,
                "Redis:ConnectTimeoutMilliseconds must be between 100 and 5000.")
            .Validate(
                options => options.OperationTimeoutMilliseconds is >= 100 and <= 5000,
                "Redis:OperationTimeoutMilliseconds must be between 100 and 5000.")
            .ValidateOnStart();
        var redisConnection = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redisConnection))
            throw new InvalidOperationException("ConnectionStrings:Redis is required.");
        var redisOptions = configuration.GetSection(RedisOptions.SectionName).Get<RedisOptions>()
            ?? new RedisOptions();
        var redisConfiguration = ConfigurationOptions.Parse(redisConnection);
        redisConfiguration.AbortOnConnectFail = false;
        redisConfiguration.ConnectTimeout = redisOptions.ConnectTimeoutMilliseconds;
        redisConfiguration.SyncTimeout = redisOptions.OperationTimeoutMilliseconds;
        redisConfiguration.AsyncTimeout = redisOptions.OperationTimeoutMilliseconds;
        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(redisConfiguration));
        services.AddSingleton<ICommentRateLimitStore, RedisCommentRateLimitStore>();

        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.Configure<FirebaseMessagingOptions>(configuration.GetSection(FirebaseMessagingOptions.SectionName));
        services.AddHttpClient<INotificationPushSender, FirebaseNotificationPushSender>(client =>
            client.Timeout = TimeSpan.FromSeconds(15));

        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISosRequestRepository, SosRequestRepository>();
        services.AddScoped<ISafetyCircleRepository, SafetyCircleRepository>();
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IRescueRepository, RescueRepository>();
        services.AddScoped<ISosCompletionRepository, SosCompletionRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<ICredibilityRepository, CredibilityRepository>();
        services.AddScoped<ISupporterPerformanceRepository, SupporterPerformanceRepository>();
        services.AddScoped<ISupporterPresenceRepository, SupporterPresenceRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IEkycRepository, EkycRepository>();
        services.AddScoped<ISupporterRegistrationRepository, SupporterRegistrationRepository>();
        services.Configure<EkycOptions>(configuration.GetSection("Ekyc"));
        services.Configure<VnptEkycOptions>(configuration.GetSection("Vnpt"));
        services.AddHttpClient<VnptEkycProvider>(client => client.Timeout = TimeSpan.FromSeconds(20))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddScoped<MockEkycProvider>();
        services.AddScoped<IEkycProvider>(sp => {
            var mode = configuration["Ekyc:Provider"] ?? "Mock";
            return mode switch { "Mock" => sp.GetRequiredService<MockEkycProvider>(), "VNPT" => sp.GetRequiredService<VnptEkycProvider>(),
                _ => throw new InvalidOperationException("Ekyc:Provider must be Mock or VNPT.") };
        });
        services.AddScoped<IStatisticsRepository, StatisticsRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<IEvidenceRepository, EvidenceRepository>();
        services.AddScoped<IEvidenceAccessRepository, EvidenceAccessRepository>();
        services.AddScoped<ICheckpointRepository, CheckpointRepository>();
        services.AddScoped<IDangerousRouteRepository, DangerousRouteRepository>();
        services.AddScoped<IDangerZoneRepository, DangerZoneRepository>();
        services.AddScoped<IRouteRiskRepository, RouteRiskRepository>();
        services.AddScoped<IMapAiAnalysisRepository, MapAiAnalysisRepository>();
        services.AddScoped<IMapSafetyVerificationRepository, MapSafetyVerificationRepository>();
        services.AddScoped<IDatabaseHealthRepository, DatabaseHealthRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IAuthTokenRepository, AuthTokenRepository>();
        services.AddScoped<IViolationBehaviorRepository, ViolationBehaviorRepository>();
        services.AddScoped<IPenaltyRepository, PenaltyRepository>();
        services.AddScoped<IViolationEnforcementRepository, ViolationEnforcementRepository>();
        services.AddScoped<IAutomatedViolationDetectionRepository, AutomatedViolationDetectionRepository>();
        services.AddScoped<ILoginDeviceRepository, LoginDeviceRepository>();
        services.AddScoped<IAuthUnitOfWork, AuthUnitOfWork>();
        services.AddSingleton<IVerificationTokenHasher, VerificationTokenHasher>();
        services.AddSingleton<ILiveLocationStore, InMemoryLiveLocationStore>();

        return services;
    }
}
