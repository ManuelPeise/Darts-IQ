using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Web.Api.OpenApi
{
    /// <summary>Titel und Beschreibung des OpenAPI-Dokuments.</summary>
    internal sealed class DocumentInfoTransformer : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            document.Info ??= new OpenApiInfo();
            document.Info.Title = "Darts-IQ API";
            document.Info.Version = "v1";
            document.Info.Description =
                "REST-API für Darts-IQ. Geschützte Endpunkte benötigen ein JWT: " +
                "über `POST /api/Auth/Login` anmelden und den `accessToken` als Bearer-Token hinterlegen.";
            return Task.CompletedTask;
        }
    }
}
