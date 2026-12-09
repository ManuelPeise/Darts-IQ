using Data.Database;
using Microsoft.EntityFrameworkCore;

namespace Web.Api.Bundles
{
    public static class DatabaseConfiguration
    {
        public static void MigrateDatabase(this WebApplication app)
        {
            using (var scope = app.Services.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<DartIqContext>();
                
                if(dbContext.Database.GetPendingMigrations().Any())
                {
                    dbContext.Database.Migrate();
                }
            }
        }
    }
}
