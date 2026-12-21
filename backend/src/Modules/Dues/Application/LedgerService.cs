using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.SiteStructure;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Dues.Application;

/// <summary>Bağımsız bölüm carisi: bakiye, açık borçlar, işleyen gecikme tazminatı ve hesap ekstresi.</summary>
public sealed class LedgerService(AppDbContext db, IUnitDirectory units, ISiteResidency residency, ICurrentUser currentUser)
{
    public async Task<PagedResult<UnitBalanceDto>> ListAsync(LedgerListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var today = SiteClock.Today();
        var all = await units.ListAsync(null, ct);
        var states = await LedgerLoader.LoadAsync(db, null, ct);

        IEnumerable<UnitInfo> filtered = all;
        if (query.BlockId is { } blockId) filtered = filtered.Where(u => u.BlockId == blockId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(u => u.Number.Contains(term, StringComparison.OrdinalIgnoreCase)
                                           || $"{u.BlockName} / {u.Number}".Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var rows = filtered.Select(u => ToBalance(u, states.GetValueOrDefault(u.Id) ?? new UnitLedgerState(u.Id), today));
        if (query.OnlyDebtors) rows = rows.Where(IsDebtor);
        if (string.Equals(query.Sort, "debt", StringComparison.OrdinalIgnoreCase))
            rows = rows.OrderByDescending(TotalDebt);

        var list = rows.ToList();
        return new PagedResult<UnitBalanceDto>(
            list.Skip(page.Skip).Take(page.SafePageSize).ToList(), list.Count, page.SafePage, page.SafePageSize);
    }

    /// <summary>Borçlu bölümler, en çok borçlu önce: ekrandaki "yalnız borçlular + borca göre" listesinin sayfasız hali.</summary>
    internal async Task<List<UnitBalanceDto>> DebtorsAsync(Guid? blockId, CancellationToken ct)
    {
        var today = SiteClock.Today();
        var all = await units.ListAsync(null, ct);
        var states = await LedgerLoader.LoadAsync(db, null, ct);
        return all
            .Where(u => blockId is null || u.BlockId == blockId)
            .Select(u => ToBalance(u, states.GetValueOrDefault(u.Id) ?? new UnitLedgerState(u.Id), today))
            .Where(IsDebtor)
            .OrderByDescending(TotalDebt)
            .ToList();
    }

    internal static bool IsDebtor(UnitBalanceDto b) => b.Balance > 0 || b.LateFeeDue > 0;

    /// <summary>Toplam borç: bakiye (anapara − avans) + işlemiş gecikme tazminatı.</summary>
    internal static decimal TotalDebt(UnitBalanceDto b) => b.Balance + b.LateFeeDue;

    public async Task<LedgerSummaryDto> SummaryAsync(CancellationToken ct)
    {
        var today = SiteClock.Today();
        var all = await units.ListAsync(null, ct);
        var states = await LedgerLoader.LoadAsync(db, null, ct);
        var balances = all.Select(u => ToBalance(u, states.GetValueOrDefault(u.Id) ?? new UnitLedgerState(u.Id), today)).ToList();

        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var collected = await db.Set<Payment>().Where(p => p.PaymentDate >= monthStart && p.PaymentDate <= today)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;

        return new LedgerSummaryDto(
            balances.Count,
            balances.Count(IsDebtor),
            balances.Sum(b => b.OpenPrincipal),
            balances.Sum(b => b.OverduePrincipal),
            balances.Sum(b => b.LateFeeDue),
            balances.Sum(b => b.Advance),
            collected);
    }

    public async Task<UnitLedgerDto> GetUnitAsync(Guid unitId, CancellationToken ct)
    {
        var unit = (await units.ListAsync([unitId], ct)).SingleOrDefault()
            ?? throw new NotFoundException("Bağımsız bölüm bulunamadı.");
        var today = SiteClock.Today();
        var state = (await LedgerLoader.LoadAsync(db, [unitId], ct))[unitId];
        var balance = ToBalance(unit, state, today);

        return new UnitLedgerDto(balance, today, DueNow(balance), OpenItems(state, today), await EntriesAsync(unitId, ct));
    }

    /// <summary>Son <paramref name="months"/> ayın (bu ay dahil) tahakkuk ve tahsilat toplamları. İptaller net düşülür.</summary>
    public async Task<IReadOnlyList<LedgerMonthDto>> MonthlyAsync(int months, CancellationToken ct)
    {
        var window = SiteClock.LastMonths(months);
        var from = window[0];

        var accrued = await db.Set<AccrualLine>().AsNoTracking()
            .Where(l => l.Accrual.AccrualDate >= from)
            .GroupBy(l => new { l.Accrual.AccrualDate.Year, l.Accrual.AccrualDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(l => l.Amount) })
            .ToListAsync(ct);
        var collected = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.PaymentDate >= from)
            .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(p => p.Amount) })
            .ToListAsync(ct);

        return window.Select(m => new LedgerMonthDto(
                m,
                accrued.Where(a => a.Year == m.Year && a.Month == m.Month).Sum(a => a.Total),
                collected.Where(c => c.Year == m.Year && c.Month == m.Month).Sum(c => c.Total)))
            .ToList();
    }

    /// <summary>
    /// Giriş yapan kullanıcının aktif sitede halen oturduğu bölümlerin carisi. Başka bölümler asla dönmez;
    /// hiçbir bölümde oturmuyorsa boş liste.
    /// </summary>
    public async Task<IReadOnlyList<MyUnitLedgerDto>> MineAsync(CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId) return [];
        var residencies = (await residency.ListCurrentAsync(userId, ct))
            .GroupBy(r => r.UnitId)
            .Select(g => g.OrderByDescending(r => r.IsOwner).First())
            .ToList();
        if (residencies.Count == 0) return [];

        var unitIds = residencies.Select(r => r.UnitId).ToList();
        var infos = (await units.ListAsync(unitIds, ct)).ToDictionary(u => u.Id);
        var states = await LedgerLoader.LoadAsync(db, unitIds, ct);
        var today = SiteClock.Today();

        return residencies
            .Where(r => infos.ContainsKey(r.UnitId))
            .Select(r =>
            {
                var state = states[r.UnitId];
                var balance = ToBalance(infos[r.UnitId], state, today);
                return new MyUnitLedgerDto(balance, r.IsOwner ? "Owner" : "Tenant", today, DueNow(balance), OpenItems(state, today));
            })
            .OrderBy(x => x.Unit.BlockName).ThenBy(x => x.Unit.UnitNumber)
            .ToList();
    }

    private static decimal DueNow(UnitBalanceDto b) => Math.Max(0, b.OverduePrincipal + b.LateFeeDue - b.Advance);

    private static List<OpenItemDto> OpenItems(UnitLedgerState state, DateOnly today) => state.OrderedLines
        .Where(l => l.Remaining > 0 || l.FeeDue(today) > 0)
        .Select(l => new OpenItemDto(
            l.LineId, l.AccrualId, l.Title, l.Kind, l.AccrualDate, l.DueDate, l.Amount, l.Paid, l.Remaining,
            l.Remaining > 0 && today > l.DueDate ? today.DayNumber - l.DueDate.DayNumber : 0, l.FeeDue(today)))
        .ToList();

    /// <summary>Hesap ekstresi: tahakkuklar ve tahsil edilen tazminat borç, tahsilatlar alacak; yürüyen bakiye.</summary>
    internal async Task<List<LedgerEntryDto>> EntriesAsync(Guid unitId, CancellationToken ct)
    {
        var lines = await db.Set<AccrualLine>().AsNoTracking().Where(l => l.UnitId == unitId)
            .Select(l => new { l.AccrualId, l.Amount, l.Accrual.Title, l.Accrual.AccrualDate, l.Accrual.CreatedAt, l.Accrual.ReversalOfId })
            .ToListAsync(ct);
        var payments = await db.Set<Payment>().AsNoTracking().Where(p => p.UnitId == unitId)
            .Select(p => new
            {
                p.Id, p.ReceiptNo, p.PaymentDate, p.Amount, p.Method, p.CreatedAt, p.ReversalOfId,
                OriginalReceiptNo = db.Set<Payment>().Where(o => o.Id == p.ReversalOfId).Select(o => o.ReceiptNo).FirstOrDefault(),
                Fee = p.Allocations.Where(a => a.Kind == AllocationKind.LateFee).Sum(a => (decimal?)a.Amount) ?? 0,
            })
            .ToListAsync(ct);

        var raw = new List<(DateOnly Date, int Order, DateTimeOffset At, LedgerEntryType Type, string Text, decimal Amount, Guid? AccrualId, Guid? PaymentId)>();
        foreach (var l in lines)
        {
            var reversal = l.ReversalOfId is not null;
            raw.Add((l.AccrualDate, 0, l.CreatedAt, reversal ? LedgerEntryType.AccrualReversal : LedgerEntryType.Accrual,
                l.Title, l.Amount, l.AccrualId, null));
        }
        foreach (var p in payments)
        {
            var reversal = p.ReversalOfId is not null;
            var receipt = reversal ? p.OriginalReceiptNo : p.ReceiptNo;
            var label = $"Tahsilat #{receipt} ({MethodLabel(p.Method)})";
            if (p.Fee != 0)
                raw.Add((p.PaymentDate, 1, p.CreatedAt, LedgerEntryType.LateFee,
                    reversal ? $"İptal: Gecikme tazminatı (#{receipt})" : $"Gecikme tazminatı (#{receipt})", p.Fee, null, p.Id));
            raw.Add((p.PaymentDate, 2, p.CreatedAt, reversal ? LedgerEntryType.PaymentReversal : LedgerEntryType.Payment,
                reversal ? $"İptal: {label}" : label, -p.Amount, null, p.Id));
        }

        decimal running = 0;
        var entries = new List<LedgerEntryDto>(raw.Count);
        foreach (var e in raw.OrderBy(e => e.Date).ThenBy(e => e.At).ThenBy(e => e.Order))
        {
            running += e.Amount;
            entries.Add(new LedgerEntryDto(e.Date, e.Type, e.Text,
                e.Amount > 0 ? e.Amount : 0, e.Amount < 0 ? -e.Amount : 0, running, e.AccrualId, e.PaymentId));
        }
        return entries;
    }

    private static UnitBalanceDto ToBalance(UnitInfo u, UnitLedgerState s, DateOnly today) => new(
        u.Id, u.BlockId, u.BlockName, u.Number, u.Floor, u.Type,
        s.Balance, s.OpenPrincipal, s.OverduePrincipal(today), s.LateFeeDue(today), s.Advance,
        s.Payments.Where(p => p.IsActive).Select(p => (DateOnly?)p.Date).Max());

    private static string MethodLabel(PaymentMethod m) => m switch
    {
        PaymentMethod.Cash => "Nakit",
        PaymentMethod.BankTransfer => "Havale/EFT",
        PaymentMethod.CreditCard => "Kredi kartı",
        _ => "Diğer",
    };
}
