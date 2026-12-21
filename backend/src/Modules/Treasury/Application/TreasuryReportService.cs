using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Reports;

namespace Siteteskop.Modules.Treasury.Application;

/// <summary>Gelir-gider tablosu: aidat tahsilatları (Dues) + aidat dışı gelirler ve giderler, kategori kırılımlı.</summary>
public sealed class TreasuryReportService(AppDbContext db, ICashMovementSource collections, IReportHeaderFactory headers)
{
    private const string CollectionsLabel = "Aidat ve tahakkuk tahsilatları";

    public async Task<ReportFile> IncomeExpenseAsync(DateOnly from, DateOnly to, Guid? accountId, ReportFormat format, CancellationToken ct)
    {
        string? accountName = null;
        if (accountId is { } id)
            accountName = await db.Set<CashAccount>().Where(a => a.Id == id).Select(a => a.Name).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("Hesap bulunamadı.");

        // İptal kayıtları eksi tutarlı ve aynı tarihli olduğundan toplamlar kendiliğinden nettir.
        var sums = await db.Set<CashEntry>().AsNoTracking()
            .Where(e => e.Date >= from && e.Date <= to && (accountId == null || e.AccountId == accountId))
            .GroupBy(e => e.CategoryId)
            .Select(g => new { CategoryId = g.Key, Amount = g.Sum(e => e.Amount) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Amount, ct);
        var categories = await db.Set<CashCategory>().AsNoTracking()
            .Where(c => sums.Keys.Contains(c.Id))
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(ct);
        var collected = await collections.SumCollectedAsync(from, to, accountId, ct);

        List<(string Name, decimal Amount)> Lines(CashEntryKind kind) => categories
            .Where(c => c.Kind == kind && sums[c.Id] != 0)
            .Select(c => (c.Name, sums[c.Id]))
            .ToList();

        var incomeLines = Lines(CashEntryKind.Income);
        if (collected != 0) incomeLines.Insert(0, (CollectionsLabel, collected));
        var expenseLines = Lines(CashEntryKind.Expense);
        var income = incomeLines.Sum(l => l.Amount);
        var expense = expenseLines.Sum(l => l.Amount);

        var header = await headers.CreateAsync("Gelir-gider tablosu", ReportFormatting.Period(from, to), ct);
        var sections = new List<ReportSection>();
        if (accountName is not null) sections.Add(new ReportKeyValues([new ReportKeyValue("Hesap", accountName)]));
        sections.Add(Table("Gelir", incomeLines, "Toplam gelir", income, "Bu dönemde gelir yok."));
        sections.Add(Table("Gider", expenseLines, "Toplam gider", expense, "Bu dönemde gider yok."));
        sections.Add(new ReportKeyValues(
        [
            new ReportKeyValue("Toplam gelir", ReportFormatting.Money(income)),
            new ReportKeyValue("Toplam gider", ReportFormatting.Money(expense)),
            new ReportKeyValue("Net sonuç", ReportFormatting.Money(income - expense)),
        ]));
        sections.Add(new ReportNote(
            "İptal edilen kayıtlar tutara dahil değildir. Hesaplar arası aktarım ve açılış bakiyesi bu tabloda yer almaz."));
        sections.Add(new ReportSignatures(["Yönetici", "Denetçi"]));

        var doc = new ReportDocument(header, sections);
        return ReportRenderer.Render(doc, format,
            $"gelir-gider-{ReportFormatting.Slug(header.SiteName)}-{from:yyyy-MM-dd}_{to:yyyy-MM-dd}");
    }

    private static ReportTable Table(string title, List<(string Name, decimal Amount)> lines, string totalLabel, decimal total, string empty) =>
        new(null,
            [new ReportColumn(title, ColumnKind.Text, 4), new ReportColumn("Tutar", ColumnKind.Money, 1.3f)],
            lines.Select(l => new ReportRow([l.Name, l.Amount])).ToList(),
            new ReportRow([totalLabel, total]),
            empty);
}
