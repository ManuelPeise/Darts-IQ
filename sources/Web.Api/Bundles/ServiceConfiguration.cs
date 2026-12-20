using System.Text;
using System.Threading.RateLimiting;
using Data.Database;
using Data.Database.UnitsOfWork;
using Logic.Administration;
using Logic.Authentication;
using Logic.Game;
using Logic.Game.Bots;
using Logic.Game.Engine;
using Logic.Game.Stats;
using Logic.Statistics;
using Logic.Online;
using Logic.Bots;
using Logic.Devices;
using Shared.Interfaces.Logic.Bots;
using Shared.Interfaces.Logic.Devices;
using Shared.Interfaces.Logic.Online;
using Shared.Interfaces.Logic.Statistics;
using Logic.Shared.Randomness;
using Shared.Interfaces.Logic.Game;
using Logic.Shared.Images;
using Logic.Shared.Mail;
using Shared.Interfaces.Logic.Administration;
using Shared.Interfaces.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Auth;
using Shared.Models.Entities.User;
using Shared.Models.Internal.Auth;
using Web.Api.Auth;
using Web.Api.OpenApi;
using Service.Api.Hubs;
using Shared.Models.Internal.Account;
using Shared.Models.Internal.Admin;
using Shared.Models.Internal.Profile;
using Shared.Models.Internal.Mail;
using Shared.Models.Internal.Device;

namespace Web.Api.Bundles
{
    public static class ServiceConfiguration
    {
        private const string DefaultConnectionStringName = "DartIqContext";

        public static void ConfigureServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddControllers()
                .AddApplicationPart(typeof(Service.Api.ApiControllerBase).Assembly)
                .AddJsonOptions(options =>
                {
                    // Enums als Namen ("Members") statt Zahlen; nicht freigegebene Felder (null) weglassen.
                    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
                    options.JsonSerializerOptions.Converters.Add(new Web.Api.Json.UtcDateTimeConverter());
                    options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
                });
            services.AddOpenApi(options =>
            {
                options.AddDocumentTransformer<DocumentInfoTransformer>();
                options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            });
            services.AddHttpContextAccessor();

            // Live-Verbindung (SignalR) mit denselben JSON-Regeln wie die REST-API.
            services.AddSignalR()
                .AddJsonProtocol(options =>
                {
                    options.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
                    options.PayloadSerializerOptions.Converters.Add(new Web.Api.Json.UtcDateTimeConverter());
                    options.PayloadSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
                });
            services.AddForwardedHeadersSupport(configuration);

            ConfigureDatabase(services, configuration);
            ConfigureAuthentication(services, configuration);
            ConfigureLogic(services, configuration);
        }

        private static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString(DefaultConnectionStringName);

            if (string.IsNullOrEmpty(connectionString))
            {
                throw new InvalidOperationException($"Connection string '{DefaultConnectionStringName}' not found.");
            }

            services.AddDbContext<DartIqContext>(options =>
                options.UseMySQL(connectionString));

            services.AddScoped<ICurrentUserProvider, HttpContextCurrentUserProvider>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
        }

        private static void ConfigureAuthentication(IServiceCollection services, IConfiguration configuration)
        {
            services.AddOptions<JwtSettings>()
                .Bind(configuration.GetSection(JwtSettings.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
                ?? throw new InvalidOperationException($"Configuration section '{JwtSettings.SectionName}' not found.");

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.MapInboundClaims = false;
                    // WebSockets können keinen Authorization-Header senden: Token für den Hub aus der Query lesen.
                    options.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            var token = context.Request.Query["access_token"];
                            if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments(GameHub.Path))
                            {
                                context.Token = token;
                            }

                            return Task.CompletedTask;
                        }
                    };
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey ?? string.Empty)),
                        ClockSkew = TimeSpan.FromSeconds(30),
                        NameClaimType = AuthClaimTypes.Name,
                        RoleClaimType = AuthClaimTypes.Role
                    };
                });

            services.AddAuthorization();

            // Anmelde-/Konto-Endpunkte: Anfragen je IP und Minute (Standard 10). Für E2E-Tests im Dev-Container erhöht.
            var authPermitLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(Service.Api.ApiControllerBase.AuthRateLimitPolicy, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = authPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));
            });
        }

        private static void ConfigureLogic(IServiceCollection services, IConfiguration configuration)
        {
            services.AddSingleton<IPasswordHasher<UserEntity>, PasswordHasher<UserEntity>>();
            services.AddSingleton<ITokenService, TokenService>();
            services.AddScoped<IAuthLogic, AuthLogic>();

            services.AddOptions<MailSettings>()
                .Bind(configuration.GetSection(MailSettings.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddSingleton<IEmailSender, SmtpEmailSender>();

            services.AddOptions<DeviceSettings>().Bind(configuration.GetSection(DeviceSettings.SectionName));

            services.AddOptions<AccountSettings>()
                .Bind(configuration.GetSection(AccountSettings.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddScoped<IAccountLogic, AccountLogic>();

            services.AddSingleton<IImageProcessor, SkiaImageProcessor>();

            services.AddOptions<ProfileSettings>()
                .Bind(configuration.GetSection(ProfileSettings.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddScoped<IProfileLogic, ProfileLogic>();

            services.AddOptions<AdminSeedSettings>().Bind(configuration.GetSection(AdminSeedSettings.SectionName));
            services.AddScoped<IAdminSeeder, AdminSeeder>();
            services.AddScoped<IAdminLogic, AdminLogic>();

            // Spiele
            services.AddSingleton<IRandomProvider, SystemRandomProvider>();
            services.AddSingleton<IThrowEngine, ThrowEngine>();
            services.AddSingleton<IBotPlayer, SimpleBot>();
            services.AddSingleton<IBotCatalog, SystemBotCatalog>();
            services.AddSingleton<IBotBrain, BotBrain>();
            services.AddScoped<IBotLogic, BotLogic>();
            services.AddScoped<IBotLearning, Logic.Bots.Learning.BotLearning>();
            services.AddSingleton<IGameStatsCalculator, X01StatsCalculator>();
            services.AddScoped<IGameLogic, GameLogic>();
            services.AddSingleton<IGameStateProvider, GameStateProvider>();

            // Statistiken
            services.AddScoped<IProfileAccessChecker, ProfileAccessChecker>();
            services.AddScoped<IStatisticsLogic, StatisticsLogic>();

            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IPresenceTracker, PresenceTracker>();
            services.AddSingleton<IGameNotifier, SignalRGameNotifier>();
            services.AddScoped<IOnlineMatchLogic, OnlineMatchLogic>();
            services.AddScoped<IDeviceLogic, DeviceLogic>();
            services.AddSingleton<ISensorStatusTracker, SensorStatusTracker>();
            services.AddScoped<ISensorLogic, SensorLogic>();
            services.AddScoped<IDetectionLogic, DetectionLogic>();
            services.AddSingleton<IAnnouncementSignal, AnnouncementSignal>();
        }
    }
}
