using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Sites.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Sites;

/// <summary>Site yapısı: siteler, bloklar ve bağımsız bölümler.</summary>
public sealed class SitesModule : IModule
{
    public string Name => "Sites";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<SiteService>();
        services.AddScoped<BlockService>();
        services.AddScoped<UnitService>();
        services.AddScoped<ISiteDirectory, SiteDirectory>();
        services.AddValidatorsFromAssembly(typeof(SitesModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        MapSites(app);
        MapBlocks(app);
        MapUnits(app);
    }

    private static void MapSites(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sites").WithTags("Sites").RequireAuthorization();

        g.MapGet("/", (string? search, SiteService svc, CancellationToken ct) => svc.ListAsync(search, ct))
            .WithSummary("Erişilebilen siteler (SuperAdmin için tümü).");

        g.MapGet("/{id:guid}", (Guid id, SiteService svc, CancellationToken ct) => svc.GetAsync(id, ct));

        g.MapPost("/", async (SiteRequest req, SiteService svc, CancellationToken ct) =>
            {
                var site = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/sites/{site.Id}", site);
            })
            .Validate<SiteRequest>()
            .RequireAuthorization(Policies.SuperAdmin);

        g.MapPut("/{id:guid}", (Guid id, SiteRequest req, SiteService svc, CancellationToken ct) =>
                svc.UpdateAsync(id, req, ct))
            .Validate<SiteRequest>()
            .WithSummary("Site bilgilerini güncelle (SuperAdmin veya site yöneticisi).");

        g.MapDelete("/{id:guid}", async (Guid id, SiteService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SuperAdmin);
    }

    private static void MapBlocks(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/blocks").WithTags("Blocks")
            .WithDescription("Aktif sitenin (X-Site-Id) blokları.");

        g.MapGet("/", (BlockService svc, CancellationToken ct) => svc.ListAsync(ct))
            .RequireAuthorization(Policies.SiteStaff);

        g.MapGet("/{id:guid}", (Guid id, BlockService svc, CancellationToken ct) => svc.GetAsync(id, ct))
            .RequireAuthorization(Policies.SiteStaff);

        g.MapPost("/", async (BlockRequest req, BlockService svc, CancellationToken ct) =>
            {
                var block = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/blocks/{block.Id}", block);
            })
            .Validate<BlockRequest>()
            .RequireAuthorization(Policies.SiteManagement);

        g.MapPut("/{id:guid}", (Guid id, BlockRequest req, BlockService svc, CancellationToken ct) =>
                svc.UpdateAsync(id, req, ct))
            .Validate<BlockRequest>()
            .RequireAuthorization(Policies.SiteManagement);

        g.MapDelete("/{id:guid}", async (Guid id, BlockService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteManagement);

        g.MapPost("/{id:guid}/units/bulk", (Guid id, BulkCreateUnitsRequest req, UnitService svc, CancellationToken ct) =>
                svc.BulkCreateAsync(id, req, ct))
            .Validate<BulkCreateUnitsRequest>()
            .RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Blokta toplu bağımsız bölüm oluştur (kat aralığı × kat başına birim).");
    }

    private static void MapUnits(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/units").WithTags("Units")
            .WithDescription("Aktif sitenin (X-Site-Id) bağımsız bölümleri.");

        g.MapGet("/", ([AsParameters] UnitListQuery query, UnitService svc, CancellationToken ct) =>
                svc.ListAsync(query, ct))
            .RequireAuthorization(Policies.SiteStaff);

        g.MapGet("/summary", (UnitService svc, CancellationToken ct) => svc.GetSummaryAsync(ct))
            .RequireAuthorization(Policies.SiteStaff)
            .WithSummary("Birim sayıları, alanlar ve arsa payı tutarlılık kontrolü.");

        g.MapGet("/{id:guid}", (Guid id, UnitService svc, CancellationToken ct) => svc.GetAsync(id, ct))
            .RequireAuthorization(Policies.SiteStaff);

        g.MapPost("/", async (UnitRequest req, UnitService svc, CancellationToken ct) =>
            {
                var unit = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/units/{unit.Id}", unit);
            })
            .Validate<UnitRequest>()
            .RequireAuthorization(Policies.SiteManagement);

        g.MapPut("/{id:guid}", (Guid id, UnitRequest req, UnitService svc, CancellationToken ct) =>
                svc.UpdateAsync(id, req, ct))
            .Validate<UnitRequest>()
            .RequireAuthorization(Policies.SiteManagement);

        g.MapDelete("/{id:guid}", async (Guid id, UnitService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteManagement);
    }
}
