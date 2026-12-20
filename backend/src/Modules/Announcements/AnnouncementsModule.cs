using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Announcements.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Announcements;

/// <summary>Site duyuruları: hedef (tüm site / bloklar), yayın-bitiş tarihi, sabitleme, önem, ekler ve okundu takibi.</summary>
public sealed class AnnouncementsModule : IModule
{
    public string Name => "Announcements";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<AnnouncementService>();
        services.AddValidatorsFromAssembly(typeof(AnnouncementsModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/announcements").WithTags("Announcements")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Duyurular. Sakinler yalnızca yayında olan ve kendilerine giden duyuruları görür; yönetim kadrosu hepsini yönetir.");

        g.MapGet("/", ([AsParameters] AnnouncementListQuery query, AnnouncementService svc, CancellationToken ct) => svc.ListAsync(query, ct));
        g.MapGet("/unread-count", (AnnouncementService svc, CancellationToken ct) => svc.UnreadCountAsync(ct))
            .WithSummary("Okunmamış (yayındaki) duyuru sayısı.");
        g.MapGet("/{id:guid}", (Guid id, AnnouncementService svc, CancellationToken ct) => svc.GetAsync(id, ct));
        g.MapPost("/{id:guid}/read", async (Guid id, AnnouncementService svc, CancellationToken ct) =>
            {
                await svc.MarkReadAsync(id, ct);
                return Results.NoContent();
            })
            .WithSummary("Duyuruyu okundu olarak işaretle.");
        g.MapGet("/{id:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid attachmentId, AnnouncementService svc, HttpContext http, CancellationToken ct) =>
            {
                var (content, type, name) = await svc.OpenAttachmentAsync(id, attachmentId, ct);
                http.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.File(content, type, name);
            })
            .WithSummary("Eki indir.");

        g.MapGet("/{id:guid}/readers", (Guid id, AnnouncementService svc, CancellationToken ct) => svc.ReadersAsync(id, ct))
            .RequireAuthorization(Policies.SiteStaff)
            .WithSummary("Hedef kitledeki sakinler ve okuma durumları.");
        g.MapPost("/", async (AnnouncementRequest req, AnnouncementService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/announcements/{created.Id}", created);
            })
            .RequireAuthorization(Policies.SiteStaff)
            .Validate<AnnouncementRequest>();
        g.MapPut("/{id:guid}", (Guid id, AnnouncementRequest req, AnnouncementService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteStaff)
            .Validate<AnnouncementRequest>();
        g.MapDelete("/{id:guid}", async (Guid id, AnnouncementService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteStaff);
        g.MapPost("/{id:guid}/attachments", async (Guid id, IFormFileCollection files, AnnouncementService svc, CancellationToken ct) =>
            {
                var added = await svc.AddAttachmentsAsync(id, files, ct);
                return Results.Created($"/api/announcements/{id}", added);
            })
            .RequireAuthorization(Policies.SiteStaff)
            .DisableAntiforgery()
            .WithSummary("Ek yükle (multipart/form-data, alan adı: files; dosya başına en fazla 10 MB, duyuru başına 5 dosya).");
        g.MapDelete("/{id:guid}/attachments/{attachmentId:guid}", async (Guid id, Guid attachmentId, AnnouncementService svc, CancellationToken ct) =>
            {
                await svc.DeleteAttachmentAsync(id, attachmentId, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteStaff);
    }
}
