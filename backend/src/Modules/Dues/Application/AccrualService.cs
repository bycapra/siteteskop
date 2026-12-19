using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Dues.Application;

/// <summary>
/// Tahakkuk (aidat ve ek ödeme borçlandırması). Kayıtlar değiştirilemez; düzeltme <see cref="ReverseAsync"/> ile
/// ters kayıt oluşturularak yapılır. Site filtresi otomatik uygulanır.
/// </summary>
public sealed class AccrualService(AppDbContext db, IUnitDirectory units, ITenantContext tenant)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public async Task<AccrualPreviewDto> PreviewAsync(AccrualRequest request, CancellationToken ct)
    {
        var plan = await PlanAsync(request, ct);
        var perPeriod = plan.Shares.Sum(s => s.Amount);
        return new AccrualPreviewDto(
            plan.Periods.Select(p => p.Title).ToList(), plan.Periods.Count, plan.Shares.Count,
            perPeriod, perPeriod * plan.Periods.Count, plan.Shares.Select(ToLine).ToList());
    }

    public async Task<IReadOnlyList<AccrualDto>> CreateAsync(AccrualRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LedgerLoader.LockSiteAsync(db, RequireSite(), ct);

        var plan = await PlanAsync(request, ct);
        var created = new List<Accrual>();

        foreach (var period in plan.Periods)
        {
            var accrual = new Accrual
            {
                Kind = request.Kind,
                Title = period.Title,
                Description = Clean(request.Description),
                PeriodYear = period.Year,
                PeriodMonth = period.Month,
                AccrualDate = period.AccrualDate,
                DueDate = period.DueDate,
                Method = request.Method,
                Basis = request.Basis,
                InputAmount = request.Amount,
                TotalAmount = plan.Shares.Sum(s => s.Amount),
                UnitCount = plan.Shares.Count,
                UnitTypes = plan.UnitTypes,
                BlockIds = plan.BlockIds,
                Lines = plan.Shares.Select(s => new AccrualLine { UnitId = s.Unit.Id, Weight = s.Weight, Amount = s.Amount }).ToList(),
            };
            db.Add(accrual);
            created.Add(accrual);
        }

        await db.SaveChangesAsync(ct);
        await ApplyAdvancesAsync(plan.Shares.Select(s => s.Unit.Id).ToList(), ct);
        await tx.CommitAsync(ct);

        var ids = created.Select(a => a.Id).ToList();
        return await ProjectAsync(db.Set<Accrual>().Where(a => ids.Contains(a.Id)), ct);
    }

    public async Task<PagedResult<AccrualDto>> ListAsync(AccrualListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = db.Set<Accrual>().AsQueryable();
        if (query.Kind is { } kind) q = q.Where(a => a.Kind == kind);
        if (query.Year is { } year) q = q.Where(a => a.PeriodYear == year || (a.PeriodYear == null && a.AccrualDate.Year == year));
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(a => EF.Functions.ILike(a.Title, s));
        }
        q = query.Status switch
        {
            AccrualStatus.Reversal => q.Where(a => a.ReversalOfId != null),
            AccrualStatus.Reversed => q.Where(a => db.Set<Accrual>().Any(r => r.ReversalOfId == a.Id)),
            AccrualStatus.Active => q.Where(a => a.ReversalOfId == null && !db.Set<Accrual>().Any(r => r.ReversalOfId == a.Id)),
            _ => q,
        };

        var total = await q.CountAsync(ct);
        var paged = q.OrderByDescending(a => a.AccrualDate).ThenByDescending(a => a.CreatedAt)
            .Skip(page.Skip).Take(page.SafePageSize);
        return new PagedResult<AccrualDto>(await ProjectAsync(paged, ct), total, page.SafePage, page.SafePageSize);
    }

    public async Task<AccrualDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var accrual = (await ProjectAsync(db.Set<Accrual>().Where(a => a.Id == id), ct)).SingleOrDefault()
            ?? throw new NotFoundException("Tahakkuk bulunamadı.");

        var lines = await db.Set<AccrualLine>().AsNoTracking().Where(l => l.AccrualId == id)
            .Select(l => new { l.UnitId, l.Weight, l.Amount }).ToListAsync(ct);
        var info = (await units.ListAsync(lines.Select(l => l.UnitId).ToList(), ct)).ToDictionary(u => u.Id);
        var order = info.Values.Select((u, i) => (u.Id, i)).ToDictionary(x => x.Id, x => x.i);

        var dto = lines
            .OrderBy(l => order.GetValueOrDefault(l.UnitId, int.MaxValue))
            .Select(l => info.TryGetValue(l.UnitId, out var u)
                ? new AccrualLineDto(u.Id, u.BlockId, u.BlockName, u.Number, u.Floor, u.Type, l.Weight, l.Amount)
                : new AccrualLineDto(l.UnitId, Guid.Empty, "—", "(silinmiş bölüm)", 0, "Other", l.Weight, l.Amount))
            .ToList();
        return new AccrualDetailDto(accrual, dto);
    }

    /// <summary>Tahakkuku iptal eder: aynı bölümlere ters işaretli tutarlarla yeni bir kayıt yazar.</summary>
    public async Task<AccrualDto> ReverseAsync(Guid id, ReverseAccrualRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LedgerLoader.LockSiteAsync(db, RequireSite(), ct);

        var original = await db.Set<Accrual>().AsNoTracking().Include(a => a.Lines).FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Tahakkuk bulunamadı.");
        if (original.ReversalOfId is not null)
            throw new ConflictException("İptal kaydı tekrar iptal edilemez.");
        if (await db.Set<Accrual>().AnyAsync(a => a.ReversalOfId == id, ct))
            throw new ConflictException("Bu tahakkuk zaten iptal edilmiş.");

        var reversal = new Accrual
        {
            Kind = original.Kind,
            Title = Truncate($"İptal: {original.Title}", 200),
            Description = original.Description,
            PeriodYear = original.PeriodYear,
            PeriodMonth = original.PeriodMonth,
            AccrualDate = SiteClock.Today(),
            DueDate = SiteClock.Today(),
            Method = original.Method,
            Basis = original.Basis,
            InputAmount = original.InputAmount,
            TotalAmount = -original.TotalAmount,
            UnitCount = original.UnitCount,
            UnitTypes = [.. original.UnitTypes],
            BlockIds = [.. original.BlockIds],
            ReversalOfId = original.Id,
            ReversalReason = request.Reason.Trim(),
            Lines = original.Lines.Select(l => new AccrualLine { UnitId = l.UnitId, Weight = l.Weight, Amount = -l.Amount }).ToList(),
        };
        db.Add(reversal);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Aynı anda iki iptal: benzersiz indeks ikincisini reddeder.
            throw new ConflictException("Bu tahakkuk zaten iptal edilmiş.");
        }

        // Bu tahakkuka yapılmış mahsuplar karşı kayıtla geri alınır: tahsilatlar avansa döner ve
        // bölümün diğer açık borçlarına (en eski vadeden) yeniden mahsup edilir.
        var lineIds = original.Lines.Select(l => l.Id).ToList();
        var released = await db.Set<PaymentAllocation>().AsNoTracking()
            .Where(a => lineIds.Contains(a.AccrualLineId))
            .GroupBy(a => new { a.PaymentId, a.AccrualLineId, a.Kind })
            .Select(g => new { g.Key.PaymentId, g.Key.AccrualLineId, g.Key.Kind, Amount = g.Sum(a => a.Amount) })
            .ToListAsync(ct);
        foreach (var r in released.Where(r => r.Amount != 0))
            db.Add(new PaymentAllocation { PaymentId = r.PaymentId, AccrualLineId = r.AccrualLineId, Kind = r.Kind, Amount = -r.Amount });
        await db.SaveChangesAsync(ct);

        await ApplyAdvancesAsync(original.Lines.Select(l => l.UnitId).Distinct().ToList(), ct);
        await tx.CommitAsync(ct);

        return (await ProjectAsync(db.Set<Accrual>().Where(a => a.Id == reversal.Id), ct)).Single();
    }

    /// <summary>Bir bağımsız bölüme yazılmış tüm tahakkuk satırları (iptaller dahil), tarihe göre.</summary>
    public async Task<IReadOnlyList<UnitAccrualDto>> ListForUnitAsync(Guid unitId, CancellationToken ct)
    {
        if ((await units.ListAsync([unitId], ct)).Count == 0)
            throw new NotFoundException("Bağımsız bölüm bulunamadı.");

        return await db.Set<AccrualLine>().AsNoTracking()
            .Where(l => l.UnitId == unitId)
            .OrderBy(l => l.Accrual.AccrualDate).ThenBy(l => l.Accrual.CreatedAt)
            .Select(l => new UnitAccrualDto(
                l.AccrualId, l.Accrual.Kind, l.Accrual.Title, l.Accrual.PeriodYear, l.Accrual.PeriodMonth,
                l.Accrual.AccrualDate, l.Accrual.DueDate, l.Amount,
                l.Accrual.ReversalOfId != null ? AccrualStatus.Reversal
                : db.Set<Accrual>().Any(r => r.ReversalOfId == l.AccrualId) ? AccrualStatus.Reversed
                : AccrualStatus.Active))
            .ToListAsync(ct);
    }

    /// <summary>Bölümlerin avanslarını açık borçlarına mahsup eder ve kaydeder.</summary>
    private async Task ApplyAdvancesAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct)
    {
        var withAdvance = await db.Set<Payment>().AsNoTracking()
            .Where(p => unitIds.Contains(p.UnitId)).Select(p => p.UnitId).Distinct().ToListAsync(ct);
        if (withAdvance.Count == 0) return;

        foreach (var state in (await LedgerLoader.LoadAsync(db, withAdvance, ct)).Values)
            Allocator.ApplyAdvances(db, state);
        await db.SaveChangesAsync(ct);
    }

    private Guid RequireSite() => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");

    // ---------- Plan: kapsam, dağıtım, dönemler ----------
    private sealed record Period(int? Year, int? Month, DateOnly AccrualDate, DateOnly DueDate, string Title);
    private sealed record Plan(IReadOnlyList<Distribution.Share> Shares, IReadOnlyList<Period> Periods, List<string> UnitTypes, List<Guid> BlockIds);

    private async Task<Plan> PlanAsync(AccrualRequest r, CancellationToken ct)
    {
        var all = await units.ListAsync(null, ct);

        var types = (r.UnitTypes ?? []).Distinct().ToList();
        var unknownType = types.FirstOrDefault(t => !units.UnitTypes.Contains(t));
        if (unknownType is not null)
            throw new AppValidationException("unitTypes", $"Geçersiz bölüm tipi: {unknownType}.");

        var blockIds = (r.BlockIds ?? []).Distinct().ToList();
        var siteBlocks = all.Select(u => u.BlockId).ToHashSet();
        if (blockIds.Any(b => !siteBlocks.Contains(b)))
            throw new AppValidationException("blockIds", "Seçilen bloklardan bazıları bulunamadı veya bağımsız bölümü yok.");

        var scoped = all
            .Where(u => types.Count == 0 || types.Contains(u.Type))
            .Where(u => blockIds.Count == 0 || blockIds.Contains(u.BlockId))
            .ToList();

        var shares = Distribution.Calculate(scoped, r.Method, r.Basis, r.Amount);
        var periods = BuildPeriods(r);
        await EnsureNoDuplicateDuesAsync(r, periods, ct);
        return new Plan(shares, periods, types, blockIds);
    }

    private static List<Period> BuildPeriods(AccrualRequest r)
    {
        var count = r.Kind == AccrualKind.Dues ? r.MonthCount : 1;
        var list = new List<Period>(count);
        for (var i = 0; i < count; i++)
        {
            int? year = null, month = null;
            if (r.PeriodYear is { } y && r.PeriodMonth is { } m)
            {
                var p = new DateOnly(y, m, 1).AddMonths(i);
                (year, month) = (p.Year, p.Month);
            }

            var title = Clean(r.Title) ?? (r.Kind == AccrualKind.Dues ? "Aidat" : "Tahakkuk");
            if (month is not null && (r.Kind == AccrualKind.Dues || count > 1))
                title = $"{title} - {PeriodLabel(year!.Value, month.Value)}";

            list.Add(new Period(year, month, r.AccrualDate.AddMonths(i), r.DueDate.AddMonths(i), Truncate(title, 200)));
        }
        return list;
    }

    /// <summary>Aynı dönem için iptal edilmemiş ikinci bir aidat tahakkuku oluşturulamaz.</summary>
    private async Task EnsureNoDuplicateDuesAsync(AccrualRequest r, IReadOnlyList<Period> periods, CancellationToken ct)
    {
        if (r.Kind != AccrualKind.Dues) return;
        var keys = periods.Select(p => p.Year!.Value * 100 + p.Month!.Value).ToList();

        var clash = await db.Set<Accrual>().AsNoTracking()
            .Where(a => a.Kind == AccrualKind.Dues && a.ReversalOfId == null && a.PeriodYear != null
                        && keys.Contains(a.PeriodYear.Value * 100 + a.PeriodMonth!.Value)
                        && !db.Set<Accrual>().Any(x => x.ReversalOfId == a.Id))
            .OrderBy(a => a.PeriodYear).ThenBy(a => a.PeriodMonth)
            .Select(a => new { a.PeriodYear, a.PeriodMonth })
            .FirstOrDefaultAsync(ct);
        if (clash is not null)
            throw new ConflictException(
                $"{PeriodLabel(clash.PeriodYear!.Value, clash.PeriodMonth!.Value)} dönemi için aidat tahakkuku zaten var. Önce mevcut tahakkuku iptal edin.");
    }

    private async Task<List<AccrualDto>> ProjectAsync(IQueryable<Accrual> q, CancellationToken ct)
    {
        var rows = await (
            from a in q.AsNoTracking()
            join u in db.Set<AppUser>().AsNoTracking() on a.CreatedBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            select new
            {
                a,
                ReversedById = db.Set<Accrual>().Where(r => r.ReversalOfId == a.Id).Select(r => (Guid?)r.Id).FirstOrDefault(),
                CreatedByName = u != null ? u.FullName : null,
            }).ToListAsync(ct);

        return rows
            .OrderByDescending(x => x.a.AccrualDate).ThenByDescending(x => x.a.CreatedAt)
            .Select(x => new AccrualDto(
                x.a.Id, x.a.Kind, x.a.Title, x.a.Description, x.a.PeriodYear, x.a.PeriodMonth,
                x.a.AccrualDate, x.a.DueDate, x.a.Method, x.a.Basis, x.a.InputAmount, x.a.TotalAmount, x.a.UnitCount,
                x.a.UnitTypes, x.a.BlockIds,
                x.a.ReversalOfId is not null ? AccrualStatus.Reversal : x.ReversedById is not null ? AccrualStatus.Reversed : AccrualStatus.Active,
                x.a.ReversalOfId, x.ReversedById, x.a.ReversalReason, x.a.CreatedAt, x.CreatedByName))
            .ToList();
    }

    private static AccrualLineDto ToLine(Distribution.Share s) =>
        new(s.Unit.Id, s.Unit.BlockId, s.Unit.BlockName, s.Unit.Number, s.Unit.Floor, s.Unit.Type, s.Weight, s.Amount);

    private static string PeriodLabel(int year, int month) =>
        $"{Tr.TextInfo.ToTitleCase(Tr.DateTimeFormat.GetMonthName(month))} {year}";

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

/// <summary>Site işlemlerinde "bugün": Türkiye sabit UTC+3.</summary>
internal static class SiteClock
{
    public static DateOnly Today() => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime);
}

/// <summary>Tahakkuk satırı olan bağımsız bölümün silinmesini engeller (defter geçmişi korunur).</summary>
internal sealed class AccrualUnitDeletionGuard(AppDbContext db) : IUnitDeletionGuard
{
    public async Task EnsureCanDeleteAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default)
    {
        if (await db.Set<AccrualLine>().AnyAsync(l => unitIds.Contains(l.UnitId), ct))
            throw new ConflictException("Tahakkuk kaydı bulunan bağımsız bölüm silinemez.");
        if (await db.Set<Payment>().AnyAsync(p => unitIds.Contains(p.UnitId), ct))
            throw new ConflictException("Tahsilat kaydı bulunan bağımsız bölüm silinemez.");
    }
}
