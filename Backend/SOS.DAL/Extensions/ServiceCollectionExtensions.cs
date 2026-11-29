using Microsoft.Extensions.DependencyInjection.Extensions;
using SOS.DAL.ExternalServices.Ekyc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
        var databaseConnection = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(databaseConnection))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required. " +
                "Configure the new database with the ConnectionStrings__DefaultConnection environment variable.");
        }

        services.AddScoped<ISupporterCoordinationRepository, SupporterCoordinationRepository>();
        services.TryAddScoped<IActivityContextAccessor, BackgroundActivityContextAccessor>();
        services.AddScoped<ActivityLogInterceptor>();
        services.AddScoped<ISystemLogRepository, SystemLogRepository>();
        services.AddDbContext<SosDbContext>((provider, options) =>
            options.AddInterceptors(provider.GetRequiredService<ActivityLogInterceptor>()).UseNpgsql(
                databaseConnection,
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

        services.AddOptions<GeminiReportModerationOptions>()
            .Bind(configuration.GetSection(GeminiReportModerationOptions.SectionName))
            .Validate(options => options.RequestTimeoutSeconds is >= 1 and <= 10,
                "GeminiReportModeration:RequestTimeoutSeconds must be between 1 and 10.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Model) && options.Model.Length <= 100,
                "GeminiReportModeration:Model must be a Gemini model ID.")
            .ValidateOnStart();
        services.AddHttpClient<IReportModerationClient, GeminiReportModerationClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeminiReportModerationOptions>>().Value;
            client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        }).RedactLoggedHeaders(["x-goog-api-key"]);

        services
            .AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.InstanceName)
                && System.Text.RegularExpressions.Regex.IsMatch(
                    options.InstanceName, @"^[a-zA-Z0-9][a-zA-Z0-9:_-]{0,63}$"),
                "Redis:InstanceName must be a short environment-specific key namespace.")
            .Validate(
                options => options.ConnectTimeoutMilliseconds is >= 1000 and <= 10000,
                "Redis:ConnectTimeoutMilliseconds must be between 1000 and 10000.")
            .Validate(
                options => options.OperationTimeoutMilliseconds is >= 500 and <= 5000,
                "Redis:OperationTimeoutMilliseconds must be between 500 and 5000.")
            .Validate(options => options.TransientRetryCount is >= 0 and <= 2,
                "Redis:TransientRetryCount must be between 0 and 2.")
            .Validate(options => options.TransientRetryDelayMilliseconds is >= 50 and <= 1000,
                "Redis:TransientRetryDelayMilliseconds must be between 50 and 1000.")
            .Validate(options => options.CompletionRetryWindowSeconds is >= 30 and <= 300,
                "Redis:CompletionRetryWindowSeconds must be between 30 and 300.")
            .Validate(options =>
                    (options.TransientRetryCount + 1) * options.OperationTimeoutMilliseconds
                    + options.TransientRetryCount * options.TransientRetryDelayMilliseconds < 20_000,
                "Redis transient retries must fit inside the comment reservation lease safety margin.")
            .ValidateOnStart();
        var redisConnection = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redisConnection))
            throw new InvalidOperationException("ConnectionStrings:Redis is required.");
        services.AddSingleton<IConnectionMultiplexer>(provider =>
        {
            var redisOptions = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisOptions>>().Value;
            var redisConfiguration = ConfigurationOptions.Parse(redisConnection);
            redisConfiguration.AbortOnConnectFail = false;
            redisConfiguration.ConnectTimeout = redisOptions.ConnectTimeoutMilliseconds;
            redisConfiguration.SyncTimeout = redisOptions.OperationTimeoutMilliseconds;
            redisConfiguration.AsyncTimeout = redisOptions.OperationTimeoutMilliseconds;
            redisConfiguration.ReconnectRetryPolicy = new ExponentialRetry(
                Math.Max(500, redisOptions.ConnectTimeoutMilliseconds / 2));
            redisConfiguration.LoggerFactory = provider.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>();
            var connection = ConnectionMultiplexer.Connect(redisConfiguration);
            var logger = provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RedisCommentRateLimitStore>>();
            connection.ConnectionFailed += (_, args) => logger.LogError(
                "Redis connection failed. FailureType={FailureType}, ConnectionType={ConnectionType}, " +
                "ExceptionType={ExceptionType}, IsConnected={IsConnected}.",
                args.FailureType, args.ConnectionType, args.Exception?.GetType().Name ?? "none", connection.IsConnected);
            connection.ConnectionRestored += (_, args) => logger.LogInformation(
                "Redis connection restored. ConnectionType={ConnectionType}, IsConnected={IsConnected}.",
                args.ConnectionType, connection.IsConnected);
            connection.ErrorMessage += (_, _) => logger.LogWarning(
                "Redis server returned an error response. Details were omitted to protect configuration data.");
            connection.InternalError += (_, args) => logger.LogError(
                "Redis client internal error. ExceptionType={ExceptionType}, IsConnected={IsConnected}.",
                args.Exception?.GetType().Name ?? "none", connection.IsConnected);
            connection.ConfigurationChanged += (_, _) => logger.LogInformation(
                "Redis connection configuration changed.");
            return connection;
        });
        services.AddSingleton<RedisCommentRateLimitStore>();
        services.AddSingleton<InMemoryCommentRateLimitStore>();
        services.AddSingleton<ICommentRateLimitStore, FallbackCommentRateLimitStore>();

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
        services.AddScoped<ICredibilityAccessRuleRepository, CredibilityAccessRuleRepository>();
        services.AddScoped<ISupporterPerformanceRepository, SupporterPerformanceRepository>();
        services.AddScoped<ISupporterPresenceRepository, SupporterPresenceRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IEkycRepository, EkycRepository>();
        services.AddScoped<ISupporterRegistrationRepository, SupporterRegistrationRepository>();
        services.AddScoped<ISupporterLifecycleRepository, SupporterLifecycleRepository>();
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
        services.AddScoped<IMapStatisticsRepository, MapStatisticsRepository>();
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
        services.AddScoped<IPenaltyAppealRepository, PenaltyAppealRepository>();
        services.AddScoped<ILoginDeviceRepository, LoginDeviceRepository>();
        services.AddScoped<IAuthUnitOfWork, AuthUnitOfWork>();
        services.AddSingleton<IVerificationTokenHasher, VerificationTokenHasher>();
        services.AddSingleton<ILiveLocationStore, InMemoryLiveLocationStore>();

        return services;
    }
}
