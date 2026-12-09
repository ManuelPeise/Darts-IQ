using Shared.Interfaces.Logic.Administration;

namespace Web.Api.Bundles
{
    public static class SeedConfiguration
    {
        /// <summary>Legt einen ersten Administrator an, falls keiner existiert (Konfiguration "AdminSeed").</summary>
        public static void SeedAdmin(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var seeder = scope.ServiceProvider.GetRequiredService<IAdminSeeder>();
            seeder.SeedAsync().GetAwaiter().GetResult();
        }
    }
}
