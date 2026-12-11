using Web.Api.Bundles;

// MySql.EntityFrameworkCore arbeitet intern teils synchron; dazu kommen lang laufende SignalR-Verbindungen.
// Ohne höheres Minimum wächst der Thread-Pool unter Last nur langsam (ca. 1 Thread/s) → Anfragen hängen sekundenlang.
ThreadPool.GetMinThreads(out var minWorker, out var minIo);
ThreadPool.SetMinThreads(Math.Max(minWorker, 64), Math.Max(minIo, 64));

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureServices(builder.Configuration);

var app = builder.Build();

app.ConfigureApp();

app.MigrateDatabase();

app.SeedAdmin();

app.Run();
