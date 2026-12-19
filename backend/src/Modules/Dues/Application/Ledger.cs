using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Dues.Application;

/// <summary>Gecikme tazminatı (KMK md. 20): vadesi geçen anaparaya aylık %5, gün bazında (ay = 30 gün), basit oranla.</summary>
internal static class LateFee
{
    public const decimal MonthlyRate = 0.05m;
    public const int DaysPerMonth = 30;

    public static decimal FromPrincipalDays(decimal principalDays) =>
        decimal.Round(principalDays * MonthlyRate / DaysPerMonth, 2, MidpointRounding.AwayFromZero);
}

/// <summary>Geçerli (iptal edilmemiş) bir tahakkuk satırının bellekteki durumu.</summary>
internal sealed class LineState
{
    public required Guid LineId { get; init; }
    public required Guid AccrualId { get; init; }
    public required string Title { get; init; }
    public required AccrualKind Kind { get; init; }
    public required DateOnly AccrualDate { get; init; }
    public required DateOnly DueDate { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required decimal Amount { get; init; }

    /// <summary>Anapara mahsupları; tarih, mahsubun ait olduğu tahsilatın ödeme tarihidir.</summary>
    public List<(DateOnly Date, decimal Amount)> PrincipalPaid { get; } = [];
    /// <summary>Tahsil edilen + vazgeçilen gecikme tazminatı.</summary>
    public decimal FeeSettled { get; set; }

    public decimal Paid => PrincipalPaid.Sum(p => p.Amount);
    public decimal Remaining => Math.Max(0, Amount - Paid);

    /// <summary><paramref name="asOf"/> tarihine kadar işlemiş toplam gecikme tazminatı (tahsil edilenler dahil).</summary>
    public decimal AccruedFee(DateOnly asOf)
    {
        if (asOf <= DueDate) return 0;

        var outstanding = Amount;
        var cursor = DueDate;
        decimal principalDays = 0;
        foreach (var (date, amount) in PrincipalPaid.OrderBy(p => p.Date))
        {
            if (date > cursor)
            {
                var end = date < asOf ? date : asOf;
                principalDays += Math.Max(0, outstanding) * (end.DayNumber - cursor.DayNumber);
                cursor = end;
            }
            if (date >= asOf) break;
            outstanding -= amount;
        }
        if (asOf > cursor)
            principalDays += Math.Max(0, outstanding) * (asOf.DayNumber - cursor.DayNumber);

        return LateFee.FromPrincipalDays(principalDays);
    }

    public decimal FeeDue(DateOnly asOf) => Math.Max(0, AccruedFee(asOf) - FeeSettled);
}

internal sealed class PaymentState
{
    public required Guid Id { get; init; }
    public required DateOnly Date { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required decimal Amount { get; init; }
    /// <summary>İptal edilmemiş ve kendisi iptal kaydı olmayan tahsilat: avansı yeni borçlara mahsup edilebilir.</summary>
    public required bool IsActive { get; init; }
    /// <summary>Anapara + tahsil edilen gecikme tazminatı olarak mahsup edilen nakit.</summary>
    public decimal CashAllocated { get; set; }
    public decimal Remainder => Amount - CashAllocated;
}

/// <summary>Bir bağımsız bölümün cari durumu (bellekte).</summary>
internal sealed class UnitLedgerState(Guid unitId)
{
    public Guid UnitId { get; } = unitId;
    public List<LineState> ActiveLines { get; } = [];
    public List<PaymentState> Payments { get; } = [];
    /// <summary>Tüm tahakkuk satırlarının toplamı (iptal kayıtları eksi).</summary>
    public decimal AccruedTotal { get; set; }
    public decimal FeeCollected { get; set; }
    public decimal PaidTotal => Payments.Sum(p => p.Amount);

    /// <summary>Artı: borç, eksi: alacak (avans).</summary>
    public decimal Balance => AccruedTotal + FeeCollected - PaidTotal;
    public decimal OpenPrincipal => ActiveLines.Sum(l => l.Remaining);
    public decimal Advance => Payments.Where(p => p.IsActive).Sum(p => Math.Max(0, p.Remainder));
    public decimal OverduePrincipal(DateOnly today) => ActiveLines.Where(l => l.DueDate < today).Sum(l => l.Remaining);
    public decimal LateFeeDue(DateOnly today) => ActiveLines.Sum(l => l.FeeDue(today));

    public IEnumerable<LineState> OrderedLines =>
        ActiveLines.OrderBy(l => l.DueDate).ThenBy(l => l.AccrualDate).ThenBy(l => l.CreatedAt);
}

internal sealed record PlannedAllocation(LineState Line, AllocationKind Kind, decimal Amount);

internal static class Allocator
{
    /// <summary>
    /// Nakdi borçlara dağıtır (TBK md. 100): önce işlemiş gecikme tazminatları, sonra anapara; ikisi de en eski vadeden.
    /// <paramref name="waiveLateFee"/> ise işlemiş tazminat nakit kullanılmadan kapatılır. Satır durumları güncellenir.
    /// </summary>
    public static List<PlannedAllocation> Allocate(UnitLedgerState state, decimal cash, DateOnly asOf, bool waiveLateFee)
    {
        var result = new List<PlannedAllocation>();
        var lines = state.OrderedLines.ToList();

        foreach (var line in lines)
        {
            var fee = line.FeeDue(asOf);
            if (fee <= 0) continue;
            if (waiveLateFee)
            {
                result.Add(new(line, AllocationKind.LateFeeWaiver, fee));
                line.FeeSettled += fee;
            }
            else if (cash > 0)
            {
                var take = Math.Min(cash, fee);
                result.Add(new(line, AllocationKind.LateFee, take));
                line.FeeSettled += take;
                cash -= take;
            }
        }

        foreach (var line in lines)
        {
            if (cash <= 0) break;
            var take = Math.Min(cash, line.Remaining);
            if (take <= 0) continue;
            result.Add(new(line, AllocationKind.Principal, take));
            line.PrincipalPaid.Add((asOf, take));
            cash -= take;
        }
        return result;
    }

    /// <summary>
    /// Avansı (mahsup edilmemiş tahsilat kalanı) açık borçlara mahsup eder: en eski tahsilattan başlayarak, her biri
    /// kendi ödeme tarihi itibarıyla. Oluşan kayıtlar context'e eklenir; çağıran kaydeder.
    /// </summary>
    public static void ApplyAdvances(AppDbContext db, UnitLedgerState state)
    {
        foreach (var payment in state.Payments.Where(p => p.IsActive && p.Remainder > 0).OrderBy(p => p.Date).ThenBy(p => p.CreatedAt))
        {
            if (state.OpenPrincipal <= 0 && state.ActiveLines.All(l => l.FeeDue(payment.Date) <= 0)) break;
            foreach (var a in Allocate(state, payment.Remainder, payment.Date, waiveLateFee: false))
            {
                db.Add(new PaymentAllocation { PaymentId = payment.Id, AccrualLineId = a.Line.LineId, Kind = a.Kind, Amount = a.Amount });
                payment.CashAllocated += a.Amount;
                if (a.Kind == AllocationKind.LateFee) state.FeeCollected += a.Amount;
            }
        }
    }
}

/// <summary>Cari durumu veritabanından yükler (aktif site filtresi uygulanır).</summary>
internal static class LedgerLoader
{
    public static async Task<Dictionary<Guid, UnitLedgerState>> LoadAsync(
        AppDbContext db, IReadOnlyCollection<Guid>? unitIds, CancellationToken ct)
    {
        var lines = await db.Set<AccrualLine>().AsNoTracking()
            .Where(l => unitIds == null || unitIds.Contains(l.UnitId))
            .Select(l => new
            {
                l.Id, l.UnitId, l.AccrualId, l.Amount, l.Accrual.Title, l.Accrual.Kind, l.Accrual.AccrualDate, l.Accrual.DueDate,
                l.Accrual.CreatedAt,
                IsActive = l.Accrual.ReversalOfId == null && !db.Set<Accrual>().Any(r => r.ReversalOfId == l.AccrualId),
            })
            .ToListAsync(ct);

        var payments = await db.Set<Payment>().AsNoTracking()
            .Where(p => unitIds == null || unitIds.Contains(p.UnitId))
            .Select(p => new
            {
                p.Id, p.UnitId, p.PaymentDate, p.Amount, p.CreatedAt,
                IsActive = p.ReversalOfId == null && !db.Set<Payment>().Any(r => r.ReversalOfId == p.Id),
            })
            .ToListAsync(ct);

        var allocations = await db.Set<PaymentAllocation>().AsNoTracking()
            .Where(a => unitIds == null || unitIds.Contains(a.Payment.UnitId))
            .Select(a => new { a.PaymentId, a.AccrualLineId, a.Kind, a.Amount, a.Payment.PaymentDate, a.Payment.UnitId })
            .ToListAsync(ct);

        var states = new Dictionary<Guid, UnitLedgerState>();
        UnitLedgerState Get(Guid id) => states.TryGetValue(id, out var s) ? s : states[id] = new UnitLedgerState(id);
        foreach (var id in unitIds ?? []) Get(id);

        var lineStates = new Dictionary<Guid, LineState>();
        foreach (var l in lines)
        {
            var s = Get(l.UnitId);
            s.AccruedTotal += l.Amount;
            if (!l.IsActive) continue;
            var ls = new LineState
            {
                LineId = l.Id, AccrualId = l.AccrualId, Title = l.Title, Kind = l.Kind, AccrualDate = l.AccrualDate,
                DueDate = l.DueDate, CreatedAt = l.CreatedAt, Amount = l.Amount,
            };
            s.ActiveLines.Add(ls);
            lineStates[l.Id] = ls;
        }

        var paymentStates = new Dictionary<Guid, PaymentState>();
        foreach (var p in payments)
        {
            var ps = new PaymentState { Id = p.Id, Date = p.PaymentDate, CreatedAt = p.CreatedAt, Amount = p.Amount, IsActive = p.IsActive };
            Get(p.UnitId).Payments.Add(ps);
            paymentStates[p.Id] = ps;
        }

        foreach (var a in allocations)
        {
            var s = Get(a.UnitId);
            if (a.Kind != AllocationKind.LateFeeWaiver && paymentStates.TryGetValue(a.PaymentId, out var ps))
                ps.CashAllocated += a.Amount;
            if (a.Kind == AllocationKind.LateFee) s.FeeCollected += a.Amount;

            if (!lineStates.TryGetValue(a.AccrualLineId, out var line)) continue; // iptal edilmiş tahakkuk
            if (a.Kind == AllocationKind.Principal) line.PrincipalPaid.Add((a.PaymentDate, a.Amount));
            else line.FeeSettled += a.Amount;
        }

        return states;
    }

    /// <summary>
    /// Sitenin cari kayıtlarını işlem sonuna kadar kilitler (makbuz numarası ve aynı borcun iki kez kapatılmasına karşı).
    /// Açık bir transaction içinde çağrılmalıdır.
    /// </summary>
    public static async Task LockSiteAsync(AppDbContext db, Guid siteId, CancellationToken ct)
    {
        var key = BitConverter.ToInt64(siteId.ToByteArray(), 0);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", ct);
    }
}
