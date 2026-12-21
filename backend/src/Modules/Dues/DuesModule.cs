using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Dues.Application;
using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Reports;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Dues;

/// <summary>
/// Aidat, tahakkuk, tahsilat ve daire carisi: bağımsız bölümlere borç yazma, ödemeleri borçlara mahsup etme,
/// gecikme tazminatı (değiştirilemez defter kayıtları).
/// </summary>
public sealed class DuesModule : IModule
{
    public string Name => "Dues";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<AccrualService>();
        services.AddScoped<PaymentService>();
        services.AddScoped<LedgerService>();
        services.AddScoped<DuesReportService>();
        services.AddScoped<ICashMovementSource, PaymentCashMovementSource>();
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

        var p = app.MapGroup("/api/payments").WithTags("Payments")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Aktif sitenin tahsilatları. Kayıtlar değiştirilemez; iptal ters kayıtla yapılır.");

        p.MapGet("/", ([AsParameters] PaymentListQuery query, PaymentService svc, CancellationToken ct) => svc.ListAsync(query, ct));

        p.MapGet("/{id:guid}", (Guid id, PaymentService svc, CancellationToken ct) => svc.GetAsync(id, ct));

        p.MapPost("/preview", (PaymentRequest req, PaymentService svc, CancellationToken ct) => svc.PreviewAsync(req, ct))
            .Validate<PaymentRequest>()
            .WithSummary("Kaydetmeden mahsup planını ve gecikme tazminatını hesapla.");

        p.MapPost("/", async (PaymentRequest req, PaymentService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/payments/{created.Payment.Id}", created);
            })
            .Validate<PaymentRequest>()
            .WithSummary("Tahsilat kaydet (önce gecikme tazminatı, sonra en eski vadeli borç; artan avans olur).");

        p.MapPost("/{id:guid}/reverse", async (Guid id, ReversePaymentRequest req, PaymentService svc, CancellationToken ct) =>
            {
                var reversal = await svc.ReverseAsync(id, req, ct);
                return Results.Created($"/api/payments/{reversal.Payment.Id}", reversal);
            })
            .Validate<ReversePaymentRequest>()
            .WithSummary("Tahsilatı iptal et (ters kayıt).");

        var l = app.MapGroup("/api/ledger").WithTags("Ledger")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Bağımsız bölüm carileri: bakiye, gecikme tazminatı, hesap ekstresi.");

        l.MapGet("/summary", (LedgerService svc, CancellationToken ct) => svc.SummaryAsync(ct));

        l.MapGet("/units", ([AsParameters] LedgerListQuery query, LedgerService svc, CancellationToken ct) => svc.ListAsync(query, ct));

        l.MapGet("/units/{unitId:guid}", (Guid unitId, LedgerService svc, CancellationToken ct) => svc.GetUnitAsync(unitId, ct))
            .WithSummary("Bölümün açık borçları ve hesap ekstresi.");

        l.MapGet("/monthly", (int? months, LedgerService svc, CancellationToken ct) => svc.MonthlyAsync(months ?? 12, ct))
            .WithSummary("Son N ayın (bu ay dahil, varsayılan 12, en fazla 24) tahakkuk ve tahsilat toplamları.");

        // Sakinin kendi carisi: finans yetkisi gerekmez, yalnızca kendi oturduğu bölümler döner.
        app.MapGet("/api/ledger/mine", (LedgerService svc, CancellationToken ct) => svc.MineAsync(ct))
            .WithTags("Ledger")
            .RequireAuthorization(Policies.SiteMember)
            .WithSummary("Giriş yapan kullanıcının halen oturduğu bölümlerin bakiyesi ve açık borçları.");

        var r = app.MapGroup("/api/reports").WithTags("Reports")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Resmi belge olarak raporlar: ?format=pdf (varsayılan) | xlsx; dosya döner.");

        r.MapGet("/debtors", async (Guid? blockId, string? format, DuesReportService svc, CancellationToken ct) =>
                ReportRequest.ToResult(await svc.DebtorsAsync(blockId, ReportRequest.ParseFormat(format), ct)))
            .WithSummary("Borçlu listesi (bugün itibarıyla, en çok borçlu önce).");

        r.MapGet("/unit-statement/{unitId:guid}", async (Guid unitId, DateOnly? from, DateOnly? to, string? format,
                DuesReportService svc, CancellationToken ct) =>
            {
                var fmt = ReportRequest.ParseFormat(format);
                var (f, t) = ReportRequest.ValidatePeriod(from, to);
                return ReportRequest.ToResult(await svc.UnitStatementAsync(unitId, f, t, fmt, ct));
            })
            .WithSummary("Bölüm hesap ekstresi: devreden bakiye, dönem hareketleri, açık kalemler.");

        r.MapGet("/collections", async (DateOnly? from, DateOnly? to, Guid? accountId, PaymentMethod? method, string? format,
                DuesReportService svc, CancellationToken ct) =>
            {
                var fmt = ReportRequest.ParseFormat(format);
                var (f, t) = ReportRequest.ValidatePeriod(from, to);
                return ReportRequest.ToResult(await svc.CollectionsAsync(f, t, accountId, method, fmt, ct));
            })
            .WithSummary("Dönemin tahsilat dökümü (iptaller işaretli, toplam net).");

        // Sakinin kendi ekstresi: finans yetkisi gerekmez, yalnızca halen oturduğu bölüm.
        app.MapGet("/api/reports/my-statement/{unitId:guid}", async (Guid unitId, DateOnly? from, DateOnly? to, string? format,
                DuesReportService svc, CancellationToken ct) =>
            {
                var fmt = ReportRequest.ParseFormat(format);
                var (f, t) = ReportRequest.ValidatePeriod(from, to);
                return ReportRequest.ToResult(await svc.MyStatementAsync(unitId, f, t, fmt, ct));
            })
            .WithTags("Reports")
            .RequireAuthorization(Policies.SiteMember)
            .WithSummary("Giriş yapan sakinin oturduğu bölümün ekstresi (giriş tarihinden itibaren).");
    }
}
