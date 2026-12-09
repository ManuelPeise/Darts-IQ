using Data.Database;
using Microsoft.EntityFrameworkCore;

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

            ConfigureDatabase(services, configuration);

        }

        private static void ConfigureDatabase(IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString(DefaultConnectionStringName);

            if(string.IsNullOrEmpty(connectionString))
            {
                throw new InvalidOperationException($"Connection string '{DefaultConnectionStringName}' not found.");
            }

            services.AddDbContext<DartIqContext>(options =>
                options.UseMySQL(connectionString));
        }
    }
}
