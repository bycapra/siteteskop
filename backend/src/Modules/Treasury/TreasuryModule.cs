using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Treasury.Application;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Reports;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Treasury;

/// <summary>Kasa ve banka hesapları, gelir/gider kategorileri, gider ve aidat dışı gelir kayıtları.</summary>
public sealed class TreasuryModule : IModule
{
    public string Name => "Treasury";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<CashAccountService>();
        services.AddScoped<CashCategoryService>();
        services.AddScoped<CashEntryService>();
        services.AddScoped<TreasuryReportService>();
        services.AddScoped<ICashAccountDirectory, CashAccountDirectory>();
        services.AddScoped<ICashEntryDirectory, CashEntryDirectory>();
        services.AddValidatorsFromAssembly(typeof(TreasuryModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var a = app.MapGroup("/api/cash-accounts").WithTags("CashAccounts")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Aktif sitenin kasa ve banka hesapları (bakiyeleriyle). İlk kullanımda \"Kasa\" hesabı oluşturulur.");

        a.MapGet("/", (CashAccountService svc, CancellationToken ct) => svc.ListAsync(ct));
        a.MapGet("/{id:guid}", (Guid id, CashAccountService svc, CancellationToken ct) => svc.GetAsync(id, ct));
        a.MapPost("/", async (CashAccountRequest req, CashAccountService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/cash-accounts/{created.Id}", created);
            })
            .Validate<CashAccountRequest>();
        a.MapPut("/{id:guid}", (Guid id, CashAccountRequest req, CashAccountService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .Validate<CashAccountRequest>();
        a.MapDelete("/{id:guid}", async (Guid id, CashAccountService svc, CancellationToken ct) =>
        {
            await svc.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        var c = app.MapGroup("/api/cash-categories").WithTags("CashCategories")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Gelir/gider kategorileri. İlk kullanımda hazır liste eklenir.");

        c.MapGet("/", (CashEntryKind? kind, CashCategoryService svc, CancellationToken ct) => svc.ListAsync(kind, ct));
        c.MapPost("/", async (CashCategoryRequest req, CashCategoryService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/cash-categories/{created.Id}", created);
            })
            .Validate<CashCategoryRequest>();
        c.MapPut("/{id:guid}", (Guid id, CashCategoryRequest req, CashCategoryService svc, CancellationToken ct) => svc.UpdateAsync(id, req, ct))
            .Validate<CashCategoryRequest>();
        c.MapDelete("/{id:guid}", async (Guid id, CashCategoryService svc, CancellationToken ct) =>
        {
            await svc.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        var e = app.MapGroup("/api/cash-entries").WithTags("CashEntries")
            .RequireAuthorization(Policies.SiteFinance)
            .WithDescription("Gider ve aidat dışı gelir kayıtları. Değiştirilemez; iptal ters kayıtla yapılır.");

        e.MapGet("/", ([AsParameters] CashEntryListQuery query, CashEntryService svc, CancellationToken ct) => svc.ListAsync(query, ct));
        e.MapGet("/monthly", (int? months, CashEntryService svc, CancellationToken ct) => svc.MonthlyAsync(months ?? 12, ct))
            .WithSummary("Son N ayın (bu ay dahil, varsayılan 12, en fazla 24) gelir ve gider toplamları.");
        e.MapGet("/{id:guid}", (Guid id, CashEntryService svc, CancellationToken ct) => svc.GetAsync(id, ct));
        e.MapPost("/", async (CashEntryRequest req, CashEntryService svc, CancellationToken ct) =>
            {
                var created = await svc.CreateAsync(req, ct);
                return Results.Created($"/api/cash-entries/{created.Id}", created);
            })
            .Validate<CashEntryRequest>()
            .WithSummary("Gider veya gelir kaydet.");
        e.MapPost("/{id:guid}/reverse", async (Guid id, ReverseCashEntryRequest req, CashEntryService svc, CancellationToken ct) =>
            {
                var reversal = await svc.ReverseAsync(id, req, ct);
                return Results.Created($"/api/cash-entries/{reversal.Id}", reversal);
            })
            .Validate<ReverseCashEntryRequest>()
            .WithSummary("Kaydı iptal et (ters kayıt).");

        app.MapGet("/api/reports/income-expense", async (DateOnly? from, DateOnly? to, Guid? accountId, string? format,
                TreasuryReportService svc, CancellationToken ct) =>
            {
                var fmt = ReportRequest.ParseFormat(format);
                var (f, t) = ReportRequest.ValidatePeriod(from, to);
                return ReportRequest.ToResult(await svc.IncomeExpenseAsync(f, t, accountId, fmt, ct));
            })
            .WithTags("Reports")
            .RequireAuthorization(Policies.SiteFinance)
            .WithSummary("Gelir-gider tablosu (kategori kırılımlı, net sonuç, imza alanı).");
    }
}
