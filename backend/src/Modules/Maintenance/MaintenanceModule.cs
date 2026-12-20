using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Maintenance.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Maintenance;

/// <summary>Arıza / talepler: durum akışı, atama, yorum ve iç not, fotoğraf/dosya ekleri, gider bağlama, kategoriler.</summary>
public sealed class MaintenanceModule : IModule
{
    public string Name => "Maintenance";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<MaintenanceService>();
        services.AddScoped<MaintenanceCategoryService>();
        services.AddScoped<IUnitDeletionGuard, MaintenanceUnitDeletionGuard>();
        services.AddValidatorsFromAssembly(typeof(MaintenanceModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/maintenance-requests").WithTags("MaintenanceRequests")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Arıza ve talepler. Sakinler kendi taleplerini ve ortak alan taleplerini görür; yönetim kadrosu hepsini yürütür.");

        g.MapGet("/", ([AsParameters] MaintenanceListQuery query, MaintenanceService svc, CancellationToken ct) => svc.ListAsync(query, ct));
        g.MapGet("/summary", (MaintenanceService svc, CancellationToken ct) => svc.SummaryAsync(ct))
            .WithSummary("Görülebilen taleplerin durum sayıları (menü rozeti, genel bakış).");
        g.MapGet("/assignees", (MaintenanceService svc, CancellationToken ct) => svc.AssigneesAsync(ct))
            .RequireAuthorization(Policies.SiteStaff)
            .WithSummary("Talep atanabilecek personel.");
        g.MapGet("/unit-options", (MaintenanceService svc, CancellationToken ct) => svc.UnitOptionsAsync(ct))
            .WithSummary("Talep açılabilecek bölümler (sakine yalnızca oturduğu bölümler).");
        g.MapGet("/reporters", (MaintenanceService svc, CancellationToken ct) => svc.ReportersAsync(ct))
            .RequireAuthorization(Policies.SiteStaff)
            .WithSummary("Adına talep açılabilecek sakinler.");
        g.MapGet("/{id:guid}", (Guid id, MaintenanceService svc, CancellationToken ct) => svc.GetAsync(id, ct));
        g.MapPost("/", async (MaintenanceRequestInput req, MaintenanceService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/maintenance-requests/{created.Id}", created);
            })
            .Validate<MaintenanceRequestInput>()
            .WithSummary("Talep aç. Sakin yalnızca oturduğu bölüm veya ortak alan için açar; yönetim bir üye adına açabilir (reporterUserId).");
        g.MapPut("/{id:guid}", (Guid id, MaintenanceRequestInput req, MaintenanceService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .Validate<MaintenanceRequestInput>()
            .WithSummary("Talebi düzenle (yönetim; talep sahibi yalnızca talep açıkken).");
        g.MapPost("/{id:guid}/status", (Guid id, ChangeStatusRequest req, MaintenanceService svc, CancellationToken ct) => svc.ChangeStatusAsync(id, req, ct))
            .Validate<ChangeStatusRequest>()
            .WithSummary("Durumu değiştir. İzin verilen geçişler ayrıntıdaki actions.transitions alanındadır.");
        g.MapPut("/{id:guid}/assignment", (Guid id, AssignRequest req, MaintenanceService svc, CancellationToken ct) => svc.AssignAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<AssignRequest>()
            .WithSummary("Sorumlu personeli ve dış firma/ustayı belirle.");
        g.MapPost("/{id:guid}/comments", async (Guid id, CommentRequest req, MaintenanceService svc, CancellationToken ct) =>
            {
                var created = await svc.AddCommentAsync(id, req, ct);
                return Results.Created($"/api/maintenance-requests/{id}", created);
            })
            .Validate<CommentRequest>()
            .WithSummary("Yorum yaz (isInternal: yalnızca yönetimin gördüğü iç not).");
        g.MapPost("/{id:guid}/attachments", async (Guid id, IFormFileCollection files, [FromForm] Guid? eventId, MaintenanceService svc, CancellationToken ct) =>
            {
                var added = await svc.AddAttachmentsAsync(id, files, eventId, ct);
                return Results.Created($"/api/maintenance-requests/{id}", added);
            })
            .DisableAntiforgery()
            .WithSummary("Fotoğraf/dosya yükle (multipart/form-data, alan: files; isteğe bağlı eventId; dosya başına 10 MB, talep başına 10 dosya).");
        g.MapGet("/{id:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid attachmentId, MaintenanceService svc, HttpContext http, CancellationToken ct) =>
            {
                var (content, type, name) = await svc.OpenAttachmentAsync(id, attachmentId, ct);
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(content, type, name);
            })
            .WithSummary("Eki indir.");
        g.MapDelete("/{id:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid attachmentId, MaintenanceService svc, CancellationToken ct) =>
            {
                await svc.DeleteAttachmentAsync(id, attachmentId, ct);
                return Results.NoContent();
            });
        g.MapPost("/{id:guid}/expenses", (Guid id, LinkExpenseRequest req, MaintenanceService svc, CancellationToken ct) => svc.LinkExpenseAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<LinkExpenseRequest>()
            .WithSummary("Gelir-Gider'deki bir gider kaydını talebe bağla.");
        g.MapDelete("/{id:guid}/expenses/{cashEntryId:guid}", (Guid id, Guid cashEntryId, MaintenanceService svc, CancellationToken ct) => svc.UnlinkExpenseAsync(id, cashEntryId, ct))
            .RequireAuthorization(Policies.SiteFinance)
            .WithSummary("Gider bağlantısını kaldır (gider kaydı silinmez).");

        var c = app.MapGroup("/api/maintenance-categories").WithTags("MaintenanceCategories")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Arıza/talep kategorileri. İlk kullanımda hazır liste eklenir; yönetici/muhasebeci düzenler.");

        c.MapGet("/", (MaintenanceCategoryService svc, CancellationToken ct) => svc.ListAsync(ct));
        c.MapPost("/", async (MaintenanceCategoryRequest req, MaintenanceCategoryService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/maintenance-categories/{created.Id}", created);
            })
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<MaintenanceCategoryRequest>();
        c.MapPut("/{id:guid}", (Guid id, MaintenanceCategoryRequest req, MaintenanceCategoryService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteFinance)
            .Validate<MaintenanceCategoryRequest>();
        c.MapDelete("/{id:guid}", async (Guid id, MaintenanceCategoryService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteFinance);
    }
}
