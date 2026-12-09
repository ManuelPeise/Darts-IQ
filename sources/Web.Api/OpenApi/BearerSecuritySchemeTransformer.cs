using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Web.Api.OpenApi
{
    /// <summary>
    /// Registriert das JWT-Bearer-Schema im OpenAPI-Dokument und markiert nur die Endpunkte
    /// als geschützt, die wirklich eine Anmeldung verlangen ([Authorize] ohne [AllowAnonymous]).
    /// </summary>
    internal sealed class BearerSecuritySchemeTransformer(IAuthenticationSchemeProvider authenticationSchemeProvider)
        : IOpenApiDocumentTransformer
    {
        public const string SchemeId = "Bearer";

        public async Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            var schemes = await authenticationSchemeProvider.GetAllSchemesAsync();
            if (schemes.All(s => s.Name != JwtBearerDefaults.AuthenticationScheme))
            {
                return;
            }

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[SchemeId] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Access-Token aus `POST /api/Auth/Login` (Feld `accessToken`)."
            };

            if (document.Paths == null)
            {
                return;
            }

            foreach (var description in context.DescriptionGroups.SelectMany(group => group.Items))
            {
                var metadata = description.ActionDescriptor.EndpointMetadata;
                var requiresAuthentication = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();

                if (!requiresAuthentication || description.RelativePath == null || description.HttpMethod == null)
                {
                    continue;
                }

                var path = "/" + description.RelativePath.TrimStart('/');
                if (!document.Paths.TryGetValue(path, out var pathItem) || pathItem.Operations == null)
                {
                    continue;
                }

                if (pathItem.Operations.TryGetValue(new HttpMethod(description.HttpMethod), out var operation))
                {
                    operation.Security ??= [];
                    operation.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(SchemeId, document)] = []
                    });
                }
            }
        }
    }
}
