using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Governance.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Reports;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Governance;

/// <summary>Sitenin karar süreçleri: anketler ve genel kurul.</summary>
public sealed class GovernanceModule : IModule
{
    public string Name => "Governance";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<PollService>();
        services.AddScoped<IUnitDeletionGuard, PollUnitDeletionGuard>();
        services.AddScoped<AssemblyService>();
        services.AddScoped<AssemblyDocumentService>();
        services.AddScoped<IUnitDeletionGuard, AssemblyUnitDeletionGuard>();
        services.AddValidatorsFromAssembly(typeof(GovernanceModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        MapPolls(app);
        MapAssemblies(app);
    }

    private static void MapPolls(IEndpointRouteBuilder app)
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

    private static void MapAssemblies(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/assemblies").WithTags("Assemblies")
            .RequireAuthorization(Policies.SiteMember)
            .WithDescription("Genel kurul. Oylar salonda verilir; uygulama malik listesini, yeter sayıyı ve sonucu hesaplar.");

        g.MapGet("/", ([AsParameters] AssemblyListQuery query, AssemblyService svc, CancellationToken ct) => svc.ListAsync(query, ct))
            .WithSummary("Yönetim hepsini, malikler çağrısı yapılanları, diğer üyeler tamamlananları görür.");
        g.MapGet("/{id:guid}", (Guid id, AssemblyService svc, CancellationToken ct) => svc.GetAsync(id, ct));

        var d = g.MapGroup("/{id:guid}/documents").RequireAuthorization(Policies.SiteFinance).WithDescription("PDF belgeleri; saklanmaz, her istekte üretilir.");
        d.MapGet("/call", async (Guid id, AssemblyDocumentService svc, CancellationToken ct) => ReportRequest.ToResult(await svc.CallAsync(id, ct)))
            .WithSummary("Toplantı çağrısı ve tebliğ listesi.");
        d.MapGet("/attendance", async (Guid id, int? round, AssemblyDocumentService svc, CancellationToken ct)
                => ReportRequest.ToResult(await svc.AttendanceAsync(id, round, ct)))
            .WithSummary("Hazirun cetveli (round boşsa geçerli tur).");
        d.MapGet("/minutes", async (Guid id, AssemblyDocumentService svc, CancellationToken ct) => ReportRequest.ToResult(await svc.MinutesAsync(id, ct)))
            .WithSummary("Karar tutanağı.");

        var m = g.MapGroup("/").RequireAuthorization(Policies.SiteManagement);
        m.MapPost("/", async (AssemblyRequest req, AssemblyService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/assemblies/{created.Id}", created);
            })
            .Validate<AssemblyRequest>().WithSummary("Taslak toplantı oluştur; malik listesi kayıtlardan kurulur.");
        m.MapPut("/{id:guid}", (Guid id, AssemblyRequest req, AssemblyService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .Validate<AssemblyRequest>().WithSummary("Başlamamış toplantıyı ve gündemini düzenle.");
        m.MapDelete("/{id:guid}", async (Guid id, AssemblyService svc, CancellationToken ct) =>
            {
                await svc.DeleteAsync(id, ct);
                return Results.NoContent();
            })
            .WithSummary("Taslağı sil.");
        m.MapPut("/{id:guid}/owners", (Guid id, AssemblyOwnersRequest req, AssemblyService svc, CancellationToken ct) => svc.SetOwnersAsync(id, req, ct))
            .Validate<AssemblyOwnersRequest>().WithSummary("Sakin kaydı olmayan bölümlerin maliklerini yaz ya da bağla.");
        m.MapPost("/{id:guid}/owners/refresh", (Guid id, AssemblyService svc, CancellationToken ct) => svc.RefreshOwnersAsync(id, ct))
            .WithSummary("Malik listesini kayıtlardan yenile (elle girilenler korunur).");
        m.MapPost("/{id:guid}/call", (Guid id, AssemblyService svc, CancellationToken ct) => svc.CallAsync(id, ct))
            .WithSummary("Çağrı yap: toplantı ve gündem maliklere görünür.");
        m.MapPost("/{id:guid}/start", (Guid id, AssemblyService svc, CancellationToken ct) => svc.StartAsync(id, ct))
            .WithSummary("Toplantıyı başlat: malik listesi donar.");
        m.MapPost("/{id:guid}/adjourn", (Guid id, AssemblyService svc, CancellationToken ct) => svc.AdjournAsync(id, ct))
            .WithSummary("Yeter sayı yoksa ikinci toplantıya bırak.");
        m.MapPost("/{id:guid}/complete", (Guid id, AssemblyService svc, CancellationToken ct) => svc.CompleteAsync(id, ct));
        m.MapPost("/{id:guid}/reopen", (Guid id, AssemblyReasonRequest req, AssemblyService svc, CancellationToken ct) => svc.ReopenAsync(id, req, ct))
            .Validate<AssemblyReasonRequest>().WithSummary("Tamamlanan toplantıyı gerekçeyle düzeltmeye aç.");
        m.MapPost("/{id:guid}/cancel", (Guid id, AssemblyReasonRequest req, AssemblyService svc, CancellationToken ct) => svc.CancelAsync(id, req, ct))
            .Validate<AssemblyReasonRequest>();
        m.MapPut("/{id:guid}/board", (Guid id, AssemblyBoardRequest req, AssemblyService svc, CancellationToken ct) => svc.SetBoardAsync(id, req, ct))
            .Validate<AssemblyBoardRequest>().WithSummary("Divan başkanı ve kâtip.");
        m.MapPut("/{id:guid}/attendance", (Guid id, AssemblyAttendanceRequest req, AssemblyService svc, CancellationToken ct) => svc.SetAttendanceAsync(id, req, ct))
            .Validate<AssemblyAttendanceRequest>().WithSummary("Geçerli turda değişen katılımları işle.");
        m.MapPost("/{id:guid}/agenda/{itemId:guid}/preview", (Guid id, Guid itemId, AssemblyVotesRequest req, AssemblyService svc, CancellationToken ct)
                => svc.PreviewVotesAsync(id, itemId, req, ct))
            .Validate<AssemblyVotesRequest>().WithSummary("Kaydetmeden oy toplamı ve önerilen sonuç.");
        m.MapPut("/{id:guid}/agenda/{itemId:guid}/votes", (Guid id, Guid itemId, AssemblyVotesRequest req, AssemblyService svc, CancellationToken ct)
                => svc.SaveVotesAsync(id, itemId, req, ct))
            .Validate<AssemblyVotesRequest>().WithSummary("Maddenin oylarını, karar metnini ve sonucunu kaydet.");
    }
}
