using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FilterHub.Api.OpenApi;

/// <summary>Documents file uploads as multipart/form-data, so Swagger UI shows a file picker that works.</summary>
internal sealed class FileUploadTransformer : IOpenApiOperationTransformer
{
    private const string FormUrlEncoded = "application/x-www-form-urlencoded";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.Description.ParameterDescriptions.Any(p => p.Source == BindingSource.FormFile)
            && operation.RequestBody?.Content is { } content
            && content.Remove(FormUrlEncoded, out var body))
        {
            content["multipart/form-data"] = body;
        }

        return Task.CompletedTask;
    }
}
