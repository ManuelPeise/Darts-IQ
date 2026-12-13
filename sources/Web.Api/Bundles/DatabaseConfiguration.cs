using Data.Database;
using Microsoft.EntityFrameworkCore;

namespace Web.Api.Bundles
{
    public static class DatabaseConfiguration
    {
        /// <summary>Wie lange beim Start auf die Datenbank gewartet wird (z. B. nach einem Neustart von Docker).</summary>
        private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(90);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);

        public static void MigrateDatabase(this WebApplication app)
        {
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Database");
            var started = DateTime.UtcNow;
            var attempt = 0;

            while (true)
            {
                attempt++;
                try
                {
                    using var scope = app.Services.CreateScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<DartIqContext>();

                    if (dbContext.Database.GetPendingMigrations().Any())
                    {
                        dbContext.Database.Migrate();
                    }

                    if (attempt > 1)
                    {
                        logger.LogInformation("Datenbank nach {Attempts} Versuchen erreicht.", attempt);
                    }

                    return;
                }
                catch (Exception ex) when (DateTime.UtcNow - started < MaxWait && IsConnectionProblem(ex))
                {
                    // Datenbank startet noch oder ist im Netzwerk noch nicht auflösbar – kurz warten statt abstürzen.
                    logger.LogWarning("Datenbank noch nicht erreichbar (Versuch {Attempt}): {Message} – neuer Versuch in {Delay} s.",
                        attempt, ex.GetBaseException().Message, RetryDelay.TotalSeconds);
                    Thread.Sleep(RetryDelay);
                }
            }
        }

        /// <summary>Nur Verbindungsfehler wiederholen – fehlerhafte Migrationen sollen sofort sichtbar abbrechen.</summary>
        private static bool IsConnectionProblem(Exception ex)
            => ex is MySql.Data.MySqlClient.MySqlException { Number: 0 or 1042 }
               || ex.GetBaseException() is System.Net.Sockets.SocketException or ArgumentException
               || (ex.InnerException != null && IsConnectionProblem(ex.InnerException));
    }
}
