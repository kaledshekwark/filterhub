using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FilterHub.Api.OpenApi;

/// <summary>Adds GET /health to the document; ASP.NET Core does not describe health check endpoints itself.</summary>
internal sealed class HealthDocumentTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Paths["/health"] = new OpenApiPathItem
        {
            Operations = new Dictionary<HttpMethod, OpenApiOperation>
            {
                [HttpMethod.Get] = new()
                {
                    Summary = "Reports whether the API is running and can reach its database.",
                    Responses = new OpenApiResponses
                    {
                        ["200"] = new OpenApiResponse { Description = "Healthy" },
                        ["503"] = new OpenApiResponse { Description = "The database check failed" },
                    },
                },
            },
        };
        return Task.CompletedTask;
    }
}
