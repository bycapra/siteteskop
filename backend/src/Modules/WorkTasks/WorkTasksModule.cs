using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.WorkTasks.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.WorkTasks;

/// <summary>Görev yönetimi: tekrar eden (takvime/aralığa bağlı) ve tek seferlik işler, işaretleme, geçmiş. Yönetimin iç takibi.</summary>
public sealed class WorkTasksModule : IModule
{
    public string Name => "WorkTasks";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<WorkTaskService>();
        services.AddScoped<WorkTaskRecordService>();
        services.AddValidatorsFromAssembly(typeof(WorkTasksModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/work-tasks").WithTags("WorkTasks")
            .RequireAuthorization(Policies.SiteStaff)
            .WithDescription("Görevler: yönetimin iç takibi. Yönetim kadrosu görür; tanımları site yöneticisi yazar.");

        g.MapGet("/", ([AsParameters] WorkTaskListQuery query, WorkTaskService svc, CancellationToken ct) => svc.ListAsync(query, ct));
        g.MapGet("/assignees", (WorkTaskService svc, CancellationToken ct) => svc.AssigneesAsync(ct))
            .WithSummary("Görev atanabilecek kişiler (aktif site yöneticisi ve görevliler).");
        g.MapGet("/today", (bool? mine, WorkTaskRecordService svc, CancellationToken ct) => svc.TodayAsync(mine ?? false, ct))
            .WithSummary("Bugünün işleri, son 7 günün kaçırılanları, gecikmişler ve 7 gün içindeki tek seferlikler. mine=true: bana atanmış + atanmamış.");
        g.MapGet("/history", ([AsParameters] HistoryQuery query, WorkTaskRecordService svc, CancellationToken ct) => svc.HistoryAsync(query, ct))
            .WithSummary("Geçmiş işler (en çok 1 yıl) ve durum sayıları.");
        g.MapGet("/summary", (WorkTaskRecordService svc, CancellationToken ct) => svc.SummaryAsync(ct))
            .WithSummary("Genel bakış ve menü rozeti için özet.");
        g.MapGet("/{id:guid}", (Guid id, WorkTaskService svc, CancellationToken ct) => svc.GetAsync(id, ct))
            .WithSummary("Görev, kural sürümleri ve son 30 günün işleri.");

        g.MapPost("/", async (WorkTaskRequest req, WorkTaskService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/work-tasks/{created.Task.Id}", created.Task);
            })
            .Validate<WorkTaskRequest>().RequireAuthorization(Policies.SiteManagement);
        g.MapPut("/{id:guid}", (Guid id, WorkTaskRequest req, WorkTaskService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .Validate<WorkTaskRequest>().RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Kural/atanan değişikliği bugünden geçerli yeni sürüm açar; geçmiş değişmez.");
        g.MapPost("/{id:guid}/deactivate", (Guid id, WorkTaskService svc, CancellationToken ct) => svc.DeactivateAsync(id, ct))
            .RequireAuthorization(Policies.SiteManagement);
        g.MapPost("/{id:guid}/activate", (Guid id, WorkTaskService svc, CancellationToken ct) => svc.ActivateAsync(id, ct))
            .RequireAuthorization(Policies.SiteManagement);
        g.MapDelete("/{id:guid}", async (Guid id, WorkTaskService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Yalnızca kaydı olmayan görev silinir; kayıtlı görev pasife alınır (409).");

        g.MapPost("/{id:guid}/records", async (Guid id, RecordRequest req, WorkTaskRecordService svc, CancellationToken ct) =>
            {
                var rec = await svc.MarkAsync(id, req, ct);
                return Results.Created($"/api/work-tasks/{id}", rec);
            })
            .Validate<RecordRequest>()
            .WithSummary("Yapıldı (yönetici ve görevli) ya da atlandı (yönetici, not zorunlu). Takvimde date: en çok 30 gün geri.");
        g.MapDelete("/{id:guid}/records/{recordId:guid}", async (Guid id, Guid recordId, WorkTaskRecordService svc, CancellationToken ct) =>
            {
                await svc.UndoAsync(id, recordId, ct);
                return Results.NoContent();
            })
            .WithSummary("Geri al: işaretleyen aynı gün, site yöneticisi her zaman.");
        g.MapPost("/{id:guid}/records/{recordId:guid}/attachments", async (Guid id, Guid recordId, IFormFileCollection files,
                WorkTaskRecordService svc, CancellationToken ct) =>
            {
                var added = await svc.AddAttachmentsAsync(id, recordId, files, ct);
                return Results.Created($"/api/work-tasks/{id}", added);
            })
            .DisableAntiforgery()
            .WithSummary("Fotoğraf/dosya yükle (multipart/form-data, alan: files; dosya başına 10 MB, kayıt başına 5 dosya).");
        g.MapGet("/{id:guid}/records/{recordId:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid recordId, Guid attachmentId,
                WorkTaskRecordService svc, HttpContext http, CancellationToken ct) =>
            {
                var (content, type, name) = await svc.OpenAttachmentAsync(id, recordId, attachmentId, ct);
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(content, type, name);
            });
        g.MapDelete("/{id:guid}/records/{recordId:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid recordId, Guid attachmentId,
                WorkTaskRecordService svc, CancellationToken ct) =>
            {
                await svc.DeleteAttachmentAsync(id, recordId, attachmentId, ct);
                return Results.NoContent();
            });
    }
}
