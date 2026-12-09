namespace Web.Api.Bundles
{
    public static class ServiceConfiguration
    {
        public static void ConfigureServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddControllers()
                .AddApplicationPart(typeof(Service.Api.ApiControllerBase).Assembly);
            services.AddOpenApi();

        }
    }
}
