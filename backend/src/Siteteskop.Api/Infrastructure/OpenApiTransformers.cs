using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Siteteskop.Shared.MultiTenancy;

namespace Siteteskop.Api.Infrastructure;

/// <summary>OpenAPI dokümanına JWT Bearer güvenlik şemasını ekler.</summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken ct)
    {
        document.Info.Title = "Siteteskop API";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "POST /api/auth/login ile alınan access token.",
        };
        document.Security =
        [
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] },
        ];
        return Task.CompletedTask;
    }
}

/// <summary>Tüm operasyonlara opsiyonel <c>X-Site-Id</c> başlık parametresini ekler.</summary>
internal sealed class SiteHeaderOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken ct)
    {
        if (context.Description.RelativePath?.StartsWith("api/auth") == true)
            return Task.CompletedTask;

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = TenantMiddleware.HeaderName,
            In = ParameterLocation.Header,
            Required = false,
            Description = "Aktif site kimliği. Blok, birim ve üye işlemleri için zorunludur.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
        });
        return Task.CompletedTask;
    }
}
