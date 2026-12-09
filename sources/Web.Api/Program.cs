using Web.Api.Bundles;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureServices(builder.Configuration);

var app = builder.Build();

app.ConfigureApp();

app.MigrateDatabase();

app.EnsureStorage();

app.Run();
