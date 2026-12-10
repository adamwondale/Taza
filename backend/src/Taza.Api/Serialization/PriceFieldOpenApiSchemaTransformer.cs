using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Taza.Application.Common.Auth;

namespace Taza.Api.Serialization;

/// <summary>
/// Marks <see cref="PriceFieldAttribute"/> properties as optional in the generated OpenAPI schema
/// so <c>npm run gen:api</c> emits <c>?:</c> properties instead of required ones.
/// </summary>
public sealed class PriceFieldOpenApiSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (schema.Required is null || context.JsonTypeInfo?.Properties is null)
        {
            return Task.CompletedTask;
        }

        foreach (var property in context.JsonTypeInfo.Properties)
        {
            if (property.AttributeProvider?.IsDefined(typeof(PriceFieldAttribute), inherit: true) == true)
            {
                schema.Required.Remove(property.Name);
            }
        }

        return Task.CompletedTask;
    }
}
