using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Governance.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Governance;

/// <summary>Sitenin karar süreçleri: anketler (genel kurul aynı modüle eklenecek).</summary>
public sealed class GovernanceModule : IModule
{
    public string Name => "Governance";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<PollService>();
        services.AddScoped<IUnitDeletionGuard, PollUnitDeletionGuard>();
        services.AddValidatorsFromAssembly(typeof(GovernanceModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/polls").WithTags("Polls")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Anketler. Oy hakkı güncel sakin kaydından gelir, bölüm başına bir oydur. Seçenek sayıları anket bitince döner.");

        g.MapGet("/", ([AsParameters] PollListQuery query, PollService svc, CancellationToken ct) => svc.ListAsync(query, ct));
        g.MapGet("/pending-count", async (PollService svc, CancellationToken ct) => new { count = await svc.PendingCountAsync(ct) })
            .WithSummary("Kullanıcının oyunu bekleyen açık anket sayısı.");
        g.MapGet("/{id:guid}", (Guid id, PollService svc, CancellationToken ct) => svc.GetAsync(id, ct));
        g.MapPut("/{id:guid}/votes/{unitId:guid}", (Guid id, Guid unitId, PollVoteRequest req, PollService svc, CancellationToken ct)
                => svc.VoteAsync(id, unitId, req, ct))
            .WithSummary("Bölüm adına oy ver ya da oyu değiştir.");

        g.MapPost("/", async (PollRequest req, PollService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/polls/{created.Id}", created);
            })
            .RequireAuthorization(Policies.SiteManagement).Validate<PollRequest>()
            .WithSummary("Taslak anket oluştur.");
        g.MapPut("/{id:guid}", (Guid id, PollRequest req, PollService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteManagement).Validate<PollRequest>()
            .WithSummary("Taslağı düzenle.");
        g.MapDelete("/{id:guid}", async (Guid id, PollService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Taslağı sil.");
        g.MapPost("/{id:guid}/publish", (Guid id, PollService svc, CancellationToken ct) => svc.PublishAsync(id, ct))
            .RequireAuthorization(Policies.SiteManagement);
        g.MapPut("/{id:guid}/end", (Guid id, PollEndRequest req, PollService svc, CancellationToken ct) => svc.ExtendAsync(id, req, ct))
            .RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Açık anketin süresini uzat.");
        g.MapPost("/{id:guid}/close", (Guid id, PollService svc, CancellationToken ct) => svc.CloseAsync(id, ct))
            .RequireAuthorization(Policies.SiteManagement)
            .WithSummary("Açık anketi şimdi bitir.");
        g.MapPost("/{id:guid}/cancel", (Guid id, PollService svc, CancellationToken ct) => svc.CancelAsync(id, ct))
            .RequireAuthorization(Policies.SiteManagement);
    }
}
