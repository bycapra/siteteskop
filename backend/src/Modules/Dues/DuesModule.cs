using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Dues.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Dues;

/// <summary>Aidat ve tahakkuk: bağımsız bölümlere borç yazma (değiştirilemez defter kayıtları).</summary>
public sealed class DuesModule : IModule
{
    public string Name => "Dues";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<AccrualService>();
        services.AddScoped<IUnitDeletionGuard, AccrualUnitDeletionGuard>();
        services.AddValidatorsFromAssembly(typeof(DuesModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/accruals").WithTags("Accruals")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Aktif sitenin (X-Site-Id) tahakkukları. Kayıtlar değiştirilemez; iptal ters kayıtla yapılır.");

        g.MapGet("/", ([AsParameters] AccrualListQuery query, AccrualService svc, CancellationToken ct) => svc.ListAsync(query, ct));

        g.MapGet("/{id:guid}", (Guid id, AccrualService svc, CancellationToken ct) => svc.GetAsync(id, ct));

        g.MapPost("/preview", (AccrualRequest req, AccrualService svc, CancellationToken ct) => svc.PreviewAsync(req, ct))
            .Validate<AccrualRequest>()
            .WithSummary("Kaydetmeden dağıtımı hesapla.");

        g.MapPost("/", async (AccrualRequest req, AccrualService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/accruals/{created[0].Id}", created);
            })
            .Validate<AccrualRequest>()
            .WithSummary("Tahakkuk oluştur (aidatta birden çok ay için ayrı kayıtlar).");

        g.MapPost("/{id:guid}/reverse", async (Guid id, ReverseAccrualRequest req, AccrualService svc, CancellationToken ct) =>
            {
                var reversal = await svc.ReverseAsync(id, req, ct);
                return Results.Created($"/api/accruals/{reversal.Id}", reversal);
            })
            .Validate<ReverseAccrualRequest>()
            .WithSummary("Tahakkuku iptal et (ters kayıt).");

        g.MapGet("/by-unit/{unitId:guid}", (Guid unitId, AccrualService svc, CancellationToken ct) => svc.ListForUnitAsync(unitId, ct))
            .WithSummary("Bir bağımsız bölüme yazılmış tahakkuk satırları.");
    }
}
