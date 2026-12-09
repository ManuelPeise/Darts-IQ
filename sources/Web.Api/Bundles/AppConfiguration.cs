using Scalar.AspNetCore;
using Web.Api.OpenApi;

namespace Web.Api.Bundles
{
    public static class AppConfiguration
    {
        public static void ConfigureApp(this WebApplication app)
        {
            // Zuerst: echte Client-IP/Schema hinter dem Reverse Proxy (Rate Limiting, Logs, HTTPS-Redirect).
            app.UseForwardedHeaders();

            if (app.Environment.IsDevelopment())
            {
                // OpenAPI-Dokument: /openapi/v1.json – API-Referenz mit "Try it": /scalar
                app.MapOpenApi();
                app.MapScalarApiReference(options => options
                    .WithTitle("Darts-IQ API")
                    .AddPreferredSecuritySchemes(BearerSecuritySchemeTransformer.SchemeId));
            }

            app.UseHttpsRedirection();

            app.UseRateLimiter();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
            app.MapHub<Service.Api.Hubs.GameHub>(Service.Api.Hubs.GameHub.Path);
        }
    }
}
