using Shared.Interfaces.Logic.Administration;

namespace Web.Api.Bundles
{
    public static class SeedConfiguration
    {
        /// <summary>Legt einen ersten Administrator an, falls keiner existiert (Konfiguration "AdminSeed").</summary>
        public static void SeedAdmin(this WebApplication app)
            => SeedAdminAsync(app).GetAwaiter().GetResult();

        private static async Task SeedAdminAsync(WebApplication app)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<IAdminSeeder>();
            await seeder.SeedAsync();
        }
    }
}
