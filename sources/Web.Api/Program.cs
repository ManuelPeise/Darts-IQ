using Web.Api.Bundles;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureServices(builder.Configuration);

var app = builder.Build();

app.ConfigureApp();

app.MigrateDatabase();

app.SeedAdmin();

app.Run();
