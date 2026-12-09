using System.Text;
using System.Threading.RateLimiting;
using Data.Database;
using Data.Database.UnitsOfWork;
using Logic.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Service.Api.Controllers;
using Shared.Interfaces.Data;
using Shared.Interfaces.Logic.Auth;
using Shared.Models.Entities.User;
using Shared.Models.Internal.Auth;
using Web.Api.Auth;

namespace Web.Api.Bundles
{
    public static class ServiceConfiguration
    {
        private const string DefaultConnectionStringName = "DartIqContext";

        public static void ConfigureServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddControllers()
                .AddApplicationPart(typeof(Service.Api.ApiControllerBase).Assembly);
            services.AddOpenApi();
            services.AddHttpContextAccessor();

            ConfigureDatabase(services, configuration);
            ConfigureAuthentication(services, configuration);
            ConfigureLogic(services);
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

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(AuthController.RateLimitPolicy, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 10,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));
            });
        }

        private static void ConfigureLogic(IServiceCollection services)
        {
            services.AddSingleton<IPasswordHasher<UserEntity>, PasswordHasher<UserEntity>>();
            services.AddSingleton<ITokenService, TokenService>();
            services.AddScoped<IAuthLogic, AuthLogic>();
        }
    }
}
