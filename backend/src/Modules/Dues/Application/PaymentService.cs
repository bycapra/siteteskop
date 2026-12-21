using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Dues.Application;

/// <summary>
/// Tahsilat. Kayıtlar değiştirilemez; iptal <see cref="ReverseAsync"/> ile ters kayıtla yapılır. Tutar önce işlemiş
/// gecikme tazminatına, sonra en eski vadeli borca mahsup edilir (TBK md. 100); artan kısım avans olarak kalır ve
/// sonraki tahakkuklara otomatik mahsup edilir.
/// </summary>
public sealed class PaymentService(AppDbContext db, IUnitDirectory units, ITenantContext tenant, ICashAccountDirectory accounts)
{
    public async Task<PaymentPreviewDto> PreviewAsync(PaymentRequest request, CancellationToken ct)
    {
        await EnsureUnitAsync(request.UnitId, ct);
        EnsureDate(request.PaymentDate);

        var state = (await LedgerLoader.LoadAsync(db, [request.UnitId], ct))[request.UnitId];
        return Preview(state, request);
    }

    public async Task<PaymentDetailDto> CreateAsync(PaymentRequest request, CancellationToken ct)
    {
        await EnsureUnitAsync(request.UnitId, ct);
        EnsureDate(request.PaymentDate);
        var account = await accounts.ResolveForEntryAsync(request.AccountId, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LedgerLoader.LockSiteAsync(db, RequireSite(), ct);

        var state = (await LedgerLoader.LoadAsync(db, [request.UnitId], ct))[request.UnitId];
        var receiptNo = (await db.Set<Payment>().MaxAsync(p => p.ReceiptNo, ct) ?? 0) + 1;

        var payment = new Payment
        {
            UnitId = request.UnitId,
            ReceiptNo = receiptNo,
            PaymentDate = request.PaymentDate,
            Amount = request.Amount,
            Method = request.Method,
            AccountId = account.Id,
            PayerName = Clean(request.PayerName),
            Reference = Clean(request.Reference),
            Description = Clean(request.Description),
        };
        foreach (var a in Allocator.Allocate(state, request.Amount, request.PaymentDate, request.WaiveLateFee))
            payment.Allocations.Add(new PaymentAllocation { AccrualLineId = a.Line.LineId, Kind = a.Kind, Amount = a.Amount });

        db.Add(payment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(payment.Id, ct);
    }

    /// <summary>
    /// Tahsilatı iptal eder: eksi tutarlı, aynı ödeme tarihli bir kayıt ve tüm mahsuplarının karşı kayıtlarını yazar.
    /// Böylece kapanan borçlar yeniden açılır (gecikme tazminatı vadeden itibaren işler). Bölümün başka avansı varsa
    /// açılan borçlara mahsup edilir.
    /// </summary>
    public async Task<PaymentDetailDto> ReverseAsync(Guid id, ReversePaymentRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LedgerLoader.LockSiteAsync(db, RequireSite(), ct);

        var original = await db.Set<Payment>().AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Tahsilat bulunamadı.");
        if (original.ReversalOfId is not null)
            throw new ConflictException("İptal kaydı tekrar iptal edilemez.");
        if (await db.Set<Payment>().AnyAsync(p => p.ReversalOfId == id, ct))
            throw new ConflictException("Bu tahsilat zaten iptal edilmiş.");

        var net = await db.Set<PaymentAllocation>().AsNoTracking()
            .Where(a => a.PaymentId == id)
            .GroupBy(a => new { a.AccrualLineId, a.Kind })
            .Select(g => new { g.Key.AccrualLineId, g.Key.Kind, Amount = g.Sum(a => a.Amount) })
            .ToListAsync(ct);

        var reversal = new Payment
        {
            UnitId = original.UnitId,
            PaymentDate = original.PaymentDate,
            Amount = -original.Amount,
            Method = original.Method,
            AccountId = original.AccountId,
            PayerName = original.PayerName,
            Reference = original.Reference,
            Description = original.Description,
            ReversalOfId = original.Id,
            ReversalReason = request.Reason.Trim(),
            Allocations = net.Where(n => n.Amount != 0)
                .Select(n => new PaymentAllocation { AccrualLineId = n.AccrualLineId, Kind = n.Kind, Amount = -n.Amount })
                .ToList(),
        };
        db.Add(reversal);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Bu tahsilat zaten iptal edilmiş.");
        }

        var state = (await LedgerLoader.LoadAsync(db, [original.UnitId], ct))[original.UnitId];
        Allocator.ApplyAdvances(db, state);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(reversal.Id, ct);
    }

    public async Task<PagedResult<PaymentDto>> ListAsync(PaymentListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = await FilterAsync(query, ct);
        var total = await q.CountAsync(ct);
        var paged = q.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.CreatedAt)
            .Skip(page.Skip).Take(page.SafePageSize);
        return new PagedResult<PaymentDto>(await ProjectAsync(paged, ct), total, page.SafePage, page.SafePageSize);
    }

    /// <summary>Filtreye uyan tüm tahsilatlar (sayfasız), eskiden yeniye; raporlar için.</summary>
    internal async Task<List<PaymentDto>> QueryAllAsync(PaymentListQuery query, CancellationToken ct)
    {
        // ProjectAsync ekran için yeniden eskiye sıralar; rapor eskiden yeniye ister.
        var list = await ProjectAsync(await FilterAsync(query, ct), ct);
        return list.OrderBy(p => p.PaymentDate).ThenBy(p => p.CreatedAt).ToList();
    }

    private async Task<IQueryable<Payment>> FilterAsync(PaymentListQuery query, CancellationToken ct)
    {
        var q = db.Set<Payment>().AsQueryable();
        if (query.UnitId is { } unitId) q = q.Where(p => p.UnitId == unitId);
        if (query.AccountId is { } accountId) q = q.Where(p => p.AccountId == accountId);
        if (query.From is { } from) q = q.Where(p => p.PaymentDate >= from);
        if (query.To is { } to) q = q.Where(p => p.PaymentDate <= to);
        if (query.Method is { } method) q = q.Where(p => p.Method == method);
        q = query.Status switch
        {
            PaymentStatus.Reversal => q.Where(p => p.ReversalOfId != null),
            PaymentStatus.Reversed => q.Where(p => db.Set<Payment>().Any(r => r.ReversalOfId == p.Id)),
            PaymentStatus.Active => q.Where(p => p.ReversalOfId == null && !db.Set<Payment>().Any(r => r.ReversalOfId == p.Id)),
            _ => q,
        };
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var s = $"%{term}%";
            var matchingUnits = (await units.ListAsync(null, ct))
                .Where(u => u.Number.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || $"{u.BlockName} / {u.Number}".Contains(term, StringComparison.OrdinalIgnoreCase))
                .Select(u => u.Id).ToList();
            int? receipt = int.TryParse(term.TrimStart('#'), out var n) ? n : null;
            q = q.Where(p => matchingUnits.Contains(p.UnitId)
                             || (p.PayerName != null && EF.Functions.ILike(p.PayerName, s))
                             || (p.Reference != null && EF.Functions.ILike(p.Reference, s))
                             || (receipt != null && p.ReceiptNo == receipt));
        }
        return q;
    }

    public async Task<PaymentDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var payment = (await ProjectAsync(db.Set<Payment>().Where(p => p.Id == id), ct)).SingleOrDefault()
            ?? throw new NotFoundException("Tahsilat bulunamadı.");

        var allocations = await db.Set<PaymentAllocation>().AsNoTracking()
            .Where(a => a.PaymentId == id)
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.AccrualLine.Accrual.DueDate)
            .Select(a => new AllocationDto(a.AccrualLineId, a.AccrualLine.AccrualId, a.AccrualLine.Accrual.Title,
                a.AccrualLine.Accrual.DueDate, a.Kind, a.Amount))
            .ToListAsync(ct);
        return new PaymentDetailDto(payment, allocations);
    }

    // ---------- Yardımcılar ----------
    private static PaymentPreviewDto Preview(UnitLedgerState state, PaymentRequest r)
    {
        var openBefore = state.OpenPrincipal;
        var feeBefore = state.LateFeeDue(r.PaymentDate);
        var plan = Allocator.Allocate(state, r.Amount, r.PaymentDate, r.WaiveLateFee);

        decimal Sum(AllocationKind k) => plan.Where(a => a.Kind == k).Sum(a => a.Amount);
        var principal = Sum(AllocationKind.Principal);
        var fee = Sum(AllocationKind.LateFee);
        return new PaymentPreviewDto(
            state.UnitId, r.Amount, openBefore, feeBefore, principal, fee, Sum(AllocationKind.LateFeeWaiver),
            r.Amount - principal - fee, state.OpenPrincipal,
            plan.Select(a => new AllocationDto(a.Line.LineId, a.Line.AccrualId, a.Line.Title, a.Line.DueDate, a.Kind, a.Amount)).ToList());
    }

    private async Task<List<PaymentDto>> ProjectAsync(IQueryable<Payment> q, CancellationToken ct)
    {
        var rows = await (
            from p in q.AsNoTracking()
            join u in db.Set<AppUser>().AsNoTracking() on p.CreatedBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            select new
            {
                p,
                ReversedById = db.Set<Payment>().Where(r => r.ReversalOfId == p.Id).Select(r => (Guid?)r.Id).FirstOrDefault(),
                Principal = p.Allocations.Where(a => a.Kind == AllocationKind.Principal).Sum(a => (decimal?)a.Amount) ?? 0,
                Fee = p.Allocations.Where(a => a.Kind == AllocationKind.LateFee).Sum(a => (decimal?)a.Amount) ?? 0,
                Waived = p.Allocations.Where(a => a.Kind == AllocationKind.LateFeeWaiver).Sum(a => (decimal?)a.Amount) ?? 0,
                CreatedByName = u != null ? u.FullName : null,
            }).ToListAsync(ct);

        var info = (await units.ListAsync(rows.Select(r => r.p.UnitId).Distinct().ToList(), ct)).ToDictionary(u => u.Id);
        var accountNames = await accounts.ListAsync(rows.Select(r => r.p.AccountId).Distinct().ToList(), ct);
        return rows
            .OrderByDescending(x => x.p.PaymentDate).ThenByDescending(x => x.p.CreatedAt)
            .Select(x =>
            {
                var unit = info.GetValueOrDefault(x.p.UnitId);
                var status = x.p.ReversalOfId is not null ? PaymentStatus.Reversal
                    : x.ReversedById is not null ? PaymentStatus.Reversed : PaymentStatus.Active;
                // İptal edilmiş tahsilatın ve iptal kaydının avansı yoktur (ikisi birbirini sıfırlar).
                var advance = status == PaymentStatus.Active ? x.p.Amount - x.Principal - x.Fee : 0;
                return new PaymentDto(
                    x.p.Id, x.p.ReceiptNo, x.p.UnitId, unit?.BlockName ?? "—", unit?.Number ?? "(silinmiş bölüm)",
                    x.p.PaymentDate, x.p.Amount, x.p.Method, x.p.AccountId,
                    accountNames.TryGetValue(x.p.AccountId, out var acc) ? acc.Name : "—", x.p.PayerName, x.p.Reference, x.p.Description,
                    x.Principal, x.Fee, x.Waived, advance, status, x.p.ReversalOfId, x.ReversedById, x.p.ReversalReason,
                    x.p.CreatedAt, x.CreatedByName);
            })
            .ToList();
    }

    private async Task EnsureUnitAsync(Guid unitId, CancellationToken ct)
    {
        if ((await units.ListAsync([unitId], ct)).Count == 0)
            throw new NotFoundException("Bağımsız bölüm bulunamadı.");
    }

    private static void EnsureDate(DateOnly date)
    {
        if (date > SiteClock.Today())
            throw new AppValidationException("paymentDate", "Ödeme tarihi ileri bir tarih olamaz.");
    }

    private Guid RequireSite() => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

/// <summary>Tahsilatların kasa/banka hesaplarına girişi (hesap bakiyeleri için).</summary>
internal sealed class PaymentCashMovementSource(AppDbContext db) : ICashMovementSource
{
    public async Task<IReadOnlyDictionary<Guid, decimal>> SumByAccountAsync(CancellationToken ct = default) =>
        await db.Set<Payment>().AsNoTracking()
            .GroupBy(p => p.AccountId)
            .Select(g => new { g.Key, Amount = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.Key, x => x.Amount, ct);

    public Task<bool> AnyForAccountAsync(Guid accountId, CancellationToken ct = default) =>
        db.Set<Payment>().AnyAsync(p => p.AccountId == accountId, ct);

    public async Task<decimal> SumCollectedAsync(DateOnly from, DateOnly to, Guid? accountId, CancellationToken ct = default) =>
        await db.Set<Payment>().AsNoTracking()
            .Where(p => p.PaymentDate >= from && p.PaymentDate <= to && (accountId == null || p.AccountId == accountId))
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
}
