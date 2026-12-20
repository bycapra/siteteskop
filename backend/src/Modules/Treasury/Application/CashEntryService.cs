using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Treasury.Application;

/// <summary>
/// Gider ve aidat dışı gelir kayıtları. Değiştirilemez; iptal <see cref="ReverseAsync"/> ile eksi tutarlı, aynı tarihli
/// ters kayıtla yapılır.
/// </summary>
public sealed class CashEntryService(AppDbContext db)
{
    /// <summary>Son <paramref name="months"/> ayın (bu ay dahil) gelir ve gider toplamları. İptaller net düşülür.</summary>
    public async Task<IReadOnlyList<CashMonthDto>> MonthlyAsync(int months, CancellationToken ct)
    {
        var window = SiteClock.LastMonths(months);
        var from = window[0];
        var rows = await db.Set<CashEntry>().AsNoTracking()
            .Where(e => e.Date >= from)
            .GroupBy(e => new { e.Date.Year, e.Date.Month, e.Kind })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Kind, Total = g.Sum(e => e.Amount) })
            .ToListAsync(ct);

        decimal Sum(DateOnly m, CashEntryKind kind) =>
            rows.Where(r => r.Year == m.Year && r.Month == m.Month && r.Kind == kind).Sum(r => r.Total);
        return window.Select(m => new CashMonthDto(m, Sum(m, CashEntryKind.Income), Sum(m, CashEntryKind.Expense))).ToList();
    }

    public async Task<CashEntryPageDto> ListAsync(CashEntryListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = db.Set<CashEntry>().AsQueryable();
        if (query.Kind is { } kind) q = q.Where(e => e.Kind == kind);
        if (query.AccountId is { } accountId) q = q.Where(e => e.AccountId == accountId);
        if (query.CategoryId is { } categoryId) q = q.Where(e => e.CategoryId == categoryId);
        if (query.From is { } from) q = q.Where(e => e.Date >= from);
        if (query.To is { } to) q = q.Where(e => e.Date <= to);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(e => EF.Functions.ILike(e.Description, s)
                             || (e.Counterparty != null && EF.Functions.ILike(e.Counterparty, s))
                             || (e.DocumentNo != null && EF.Functions.ILike(e.DocumentNo, s)));
        }

        // Toplamlar durum filtresinden bağımsız: iptal kayıtları asıl kaydı sıfırlar.
        var sums = await q.GroupBy(e => e.Kind).Select(g => new { Kind = g.Key, Amount = g.Sum(e => e.Amount) }).ToListAsync(ct);
        var income = sums.Where(x => x.Kind == CashEntryKind.Income).Sum(x => x.Amount);
        var expense = sums.Where(x => x.Kind == CashEntryKind.Expense).Sum(x => x.Amount);

        q = query.Status switch
        {
            CashEntryStatus.Reversal => q.Where(e => e.ReversalOfId != null),
            CashEntryStatus.Reversed => q.Where(e => db.Set<CashEntry>().Any(r => r.ReversalOfId == e.Id)),
            CashEntryStatus.Active => q.Where(e => e.ReversalOfId == null && !db.Set<CashEntry>().Any(r => r.ReversalOfId == e.Id)),
            _ => q,
        };

        var total = await q.CountAsync(ct);
        var paged = q.OrderByDescending(e => e.Date).ThenByDescending(e => e.CreatedAt).Skip(page.Skip).Take(page.SafePageSize);
        return new CashEntryPageDto(await ProjectAsync(paged, ct), total, page.SafePage, page.SafePageSize,
            new CashEntryTotalsDto(income, expense, income - expense));
    }

    public async Task<CashEntryDto> GetAsync(Guid id, CancellationToken ct) =>
        (await ProjectAsync(db.Set<CashEntry>().Where(e => e.Id == id), ct)).SingleOrDefault()
        ?? throw new NotFoundException("Kayıt bulunamadı.");

    public async Task<CashEntryDto> CreateAsync(CashEntryRequest request, CancellationToken ct)
    {
        if (request.Date > SiteClock.Today())
            throw new AppValidationException("date", "Tarih ileri bir tarih olamaz.");

        var account = await db.Set<CashAccount>().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, ct)
            ?? throw new AppValidationException("accountId", "Hesap bulunamadı.");
        if (!account.IsActive)
            throw new AppValidationException("accountId", "Pasif hesaba kayıt yapılamaz.");

        var category = await db.Set<CashCategory>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new AppValidationException("categoryId", "Kategori bulunamadı.");
        if (category.Kind != request.Kind)
            throw new AppValidationException("categoryId",
                request.Kind == CashEntryKind.Expense ? "Gider için bir gider kategorisi seçin." : "Gelir için bir gelir kategorisi seçin.");
        if (!category.IsActive)
            throw new AppValidationException("categoryId", "Pasif kategori kullanılamaz.");

        var entry = new CashEntry
        {
            Kind = request.Kind,
            Date = request.Date,
            AccountId = account.Id,
            CategoryId = category.Id,
            Amount = request.Amount,
            Description = request.Description.Trim(),
            Counterparty = Clean(request.Counterparty),
            DocumentNo = Clean(request.DocumentNo),
        };
        db.Add(entry);
        await db.SaveChangesAsync(ct);
        return await GetAsync(entry.Id, ct);
    }

    public async Task<CashEntryDto> ReverseAsync(Guid id, ReverseCashEntryRequest request, CancellationToken ct)
    {
        var original = await db.Set<CashEntry>().AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException("Kayıt bulunamadı.");
        if (original.ReversalOfId is not null)
            throw new ConflictException("İptal kaydı tekrar iptal edilemez.");
        if (await db.Set<CashEntry>().AnyAsync(e => e.ReversalOfId == id, ct))
            throw new ConflictException("Bu kayıt zaten iptal edilmiş.");

        var reversal = new CashEntry
        {
            Kind = original.Kind,
            Date = original.Date,
            AccountId = original.AccountId,
            CategoryId = original.CategoryId,
            Amount = -original.Amount,
            Description = Truncate($"İptal: {original.Description}", 500),
            Counterparty = original.Counterparty,
            DocumentNo = original.DocumentNo,
            ReversalOfId = original.Id,
            ReversalReason = request.Reason.Trim(),
        };
        db.Add(reversal);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Bu kayıt zaten iptal edilmiş.");
        }
        return await GetAsync(reversal.Id, ct);
    }

    private async Task<List<CashEntryDto>> ProjectAsync(IQueryable<CashEntry> q, CancellationToken ct)
    {
        var rows = await (
            // Hesap ve kategori kullanılmışsa silinemez; normal (site + silinme) filtreli join yeterli.
            from e in q.AsNoTracking()
            join a in db.Set<CashAccount>() on e.AccountId equals a.Id
            join c in db.Set<CashCategory>() on e.CategoryId equals c.Id
            join u in db.Set<AppUser>().AsNoTracking() on e.CreatedBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            select new
            {
                e,
                AccountName = a.Name,
                CategoryName = c.Name,
                ReversedById = db.Set<CashEntry>().Where(r => r.ReversalOfId == e.Id).Select(r => (Guid?)r.Id).FirstOrDefault(),
                CreatedByName = u != null ? u.FullName : null,
            }).ToListAsync(ct);

        return rows
            .OrderByDescending(x => x.e.Date).ThenByDescending(x => x.e.CreatedAt)
            .Select(x => new CashEntryDto(
                x.e.Id, x.e.Kind, x.e.Date, x.e.AccountId, x.AccountName, x.e.CategoryId, x.CategoryName, x.e.Amount,
                x.e.Description, x.e.Counterparty, x.e.DocumentNo,
                x.e.ReversalOfId is not null ? CashEntryStatus.Reversal : x.ReversedById is not null ? CashEntryStatus.Reversed : CashEntryStatus.Active,
                x.e.ReversalOfId, x.ReversedById, x.e.ReversalReason, x.e.CreatedAt, x.CreatedByName))
            .ToList();
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

/// <summary><see cref="ICashEntryDirectory"/>: diğer modüllere gider/gelir kaydı bilgisi verir.</summary>
internal sealed class CashEntryDirectory(AppDbContext db) : ICashEntryDirectory
{
    public async Task<IReadOnlyDictionary<Guid, CashEntryInfo>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0) return new Dictionary<Guid, CashEntryInfo>();
        var rows = await (
            from e in db.Set<CashEntry>().AsNoTracking().Where(e => ids.Contains(e.Id))
            join a in db.Set<CashAccount>() on e.AccountId equals a.Id
            join c in db.Set<CashCategory>() on e.CategoryId equals c.Id
            select new CashEntryInfo(
                e.Id, e.Kind == CashEntryKind.Expense, e.Date, e.Amount, e.Description, c.Name, a.Name, e.Counterparty,
                e.ReversalOfId != null, db.Set<CashEntry>().Any(r => r.ReversalOfId == e.Id)))
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.Id);
    }
}
