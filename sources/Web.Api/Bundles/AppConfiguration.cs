namespace Web.Api.Bundles
{
    public static class AppConfiguration
    {
        public static void ConfigureApp(this WebApplication app)
        {
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            app.UseHttpsRedirection();

            app.UseRateLimiter();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
        }
    }
}
