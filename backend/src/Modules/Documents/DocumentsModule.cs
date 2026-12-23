using System.Globalization;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Documents.Application;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Documents;

/// <summary>Belge arşivi: kategorili belgeler, belge başına görünürlük (sadece yönetim / sakinlere açık).</summary>
public sealed class DocumentsModule : IModule
{
    public string Name => "Documents";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<DocumentService>();
        services.AddScoped<DocumentCategoryService>();
        services.AddValidatorsFromAssembly(typeof(DocumentsModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/documents").WithTags("Documents")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Belge arşivi. \"Sadece yönetim\" belgelerini yönetici ve muhasebeci görür; diğer üyeler yalnızca sakinlere açık olanları.");

        g.MapGet("/", ([AsParameters] DocumentListQuery query, DocumentService svc, CancellationToken ct) => svc.ListAsync(query, ct));
        g.MapGet("/{id:guid}", (Guid id, DocumentService svc, CancellationToken ct) => svc.GetAsync(id, ct));
        g.MapGet("/{id:guid}/file", async (Guid id, DocumentService svc, HttpContext http, CancellationToken ct) =>
            {
                var (content, type, name) = await svc.OpenFileAsync(id, ct);
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(content, type, name);
            })
            .WithSummary("Belgenin dosyasını indir.");
        g.MapPost("/", async ([FromForm] DocumentRequest req, IFormFileCollection files, HttpRequest http, DocumentService svc, CancellationToken ct) =>
            {
                // Form eşleyici "10.05.2026" değerini 5 Ekim diye okur; yalnızca yıl-ay-gün kabul edilir.
                if (!DateOnly.TryParseExact(http.Form["documentDate"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new AppValidationException("documentDate", "Belge tarihi yıl-ay-gün biçiminde olmalıdır (ör. 2026-05-10).");
                var created = await svc.CreateAsync(req, files, ct);
                return Results.Created($"/api/documents/{created.Id}", created);
            })
            .RequireAuthorization(Policies.SiteFinance)
            .DisableAntiforgery()
            .Validate<DocumentRequest>()
            .WithSummary("Belge yükle (multipart/form-data; bilgiler form alanı, dosya \"files\" alanında, tek dosya, en fazla 10 MB).");
        g.MapPut("/{id:guid}", (Guid id, DocumentRequest req, DocumentService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<DocumentRequest>()
            .WithSummary("Belge bilgilerini ve görünürlüğünü düzenle (dosya değişmez).");
        g.MapDelete("/{id:guid}", async (Guid id, DocumentService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteManagement);

        var c = app.MapGroup("/api/document-categories").WithTags("DocumentCategories")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Belge kategorileri. İlk kullanımda hazır liste eklenir; yönetici/muhasebeci düzenler.");

        c.MapGet("/", (DocumentCategoryService svc, CancellationToken ct) => svc.ListAsync(ct));
        c.MapPost("/", async (DocumentCategoryRequest req, DocumentCategoryService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/document-categories/{created.Id}", created);
            })
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<DocumentCategoryRequest>();
        c.MapPut("/{id:guid}", (Guid id, DocumentCategoryRequest req, DocumentCategoryService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<DocumentCategoryRequest>();
        c.MapDelete("/{id:guid}", async (Guid id, DocumentCategoryService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteFinance);
    }
}
