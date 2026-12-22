using Siteteskop.Modules.Dues.Domain;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Finance;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Reports;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.SiteStructure;

namespace Siteteskop.Modules.Dues.Application;

/// <summary>
/// Dues raporları (borçlu listesi, ekstre, tahsilat dökümü). Rakamlar ekrandaki uçlarla aynı koddan gelir;
/// burada yalnızca belgeye dökülür.
/// </summary>
public sealed class DuesReportService(
    LedgerService ledger,
    PaymentService payments,
    ICashAccountDirectory accounts,
    ISiteResidency residency,
    ISiteMembershipResolver memberships,
    IUnitDirectory units,
    ITenantContext tenant,
    ICurrentUser currentUser,
    IReportHeaderFactory headers)
{
    private static readonly ReportColumn[] DebtorColumns =
    [
        new("Blok", ColumnKind.Text, 1.2f),
        new("Bölüm", ColumnKind.Text, 0.8f),
        new("Sakin(ler)", ColumnKind.Text, 3),
        new("Vadesi geçmiş anapara", ColumnKind.Money, 1.4f),
        new("Toplam anapara", ColumnKind.Money, 1.4f),
        new("Gecikme tazminatı", ColumnKind.Money, 1.3f),
        new("Toplam borç", ColumnKind.Money, 1.4f),
    ];

    public async Task<ReportFile> DebtorsAsync(Guid? blockId, ReportFormat format, CancellationToken ct)
    {
        var today = SiteClock.Today();
        // Başka sitenin ya da silinmiş blok boş rapor değil 404 verir.
        if (blockId is { } b0 && !(await units.ListBlocksAsync(ct)).Any(x => x.Id == b0))
            throw new NotFoundException("Blok bulunamadı.");
        var debtors = await ledger.DebtorsAsync(blockId, ct);
        var names = await ResidentNamesAsync(ct);

        var rows = debtors.Select(b => new ReportRow(
        [
            b.BlockName, b.UnitNumber, names.GetValueOrDefault(b.UnitId) ?? "",
            b.OverduePrincipal, b.OpenPrincipal, b.LateFeeDue, LedgerService.TotalDebt(b),
        ])).ToList();
        var total = new ReportRow(
        [
            $"Toplam ({debtors.Count} bölüm)", null, null,
            debtors.Sum(b => b.OverduePrincipal), debtors.Sum(b => b.OpenPrincipal), debtors.Sum(b => b.LateFeeDue),
            debtors.Sum(LedgerService.TotalDebt),
        ]);

        var header = await headers.CreateAsync("Borçlu listesi", $"Bugün itibarıyla {ReportFormatting.Date(today)}", ct);
        var doc = new ReportDocument(header,
        [
            new ReportTable(null, DebtorColumns, rows, total, "Borçlu bölüm yok."),
            new ReportNote("Gecikme tazminatı KMK md. 20 uyarınca aylık %5 üzerinden bugüne kadar hesaplanmıştır."),
        ], Landscape: true);
        return ReportRenderer.Render(doc, format,
            $"borclu-listesi-{ReportFormatting.Slug(header.SiteName)}-{today:yyyy-MM-dd}");
    }

    private static readonly ReportColumn[] MovementColumns =
    [
        new("Tarih", ColumnKind.Date, 1),
        new("Açıklama", ColumnKind.Text, 3.5f),
        new("Borç", ColumnKind.Money, 1.2f),
        new("Alacak", ColumnKind.Money, 1.2f),
        new("Bakiye", ColumnKind.Money, 1.2f),
    ];

    private static readonly ReportColumn[] OpenItemColumns =
    [
        new("Kalem", ColumnKind.Text, 3),
        new("Vade", ColumnKind.Date, 1),
        new("Tutar", ColumnKind.Money, 1.1f),
        new("Ödenen", ColumnKind.Money, 1.1f),
        new("Kalan", ColumnKind.Money, 1.1f),
        new("Gecikme günü", ColumnKind.Integer, 0.9f),
        new("Tazminat", ColumnKind.Money, 1.1f),
    ];

    /// <summary>Finans rolleri için bölüm hesap ekstresi.</summary>
    public Task<ReportFile> UnitStatementAsync(Guid unitId, DateOnly from, DateOnly to, ReportFormat format, CancellationToken ct) =>
        StatementAsync(unitId, from, to, format, onlyUserId: null, ct);

    /// <summary>
    /// Sakinin kendi ekstresi: yalnızca halen oturduğu bölüm (değilse 404). Dönem en erken giriş tarihinden başlar;
    /// öncesi devreden bakiyeye girer (önceki sakinin hareketleri satır olarak görünmez). Sakin listesinde yalnızca
    /// kendi adı yer alır; aynı bölümdeki diğer sakinlerin (malik/kiracı) adı gösterilmez.
    /// </summary>
    public async Task<ReportFile> MyStatementAsync(Guid unitId, DateOnly from, DateOnly to, ReportFormat format, CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId) throw new NotFoundException("Bağımsız bölüm bulunamadı.");
        var records = (await residency.ListCurrentAsync(userId, ct)).Where(r => r.UnitId == unitId).ToList();
        if (records.Count == 0) throw new NotFoundException("Bağımsız bölüm bulunamadı.");

        if (records.All(r => r.MoveInDate is not null))
        {
            var moveIn = records.Min(r => r.MoveInDate!.Value);
            if (moveIn > from) from = moveIn;
            if (from > to) throw new AppValidationException("from", "Seçilen dönemde bu bölümde oturmuyordunuz.");
        }
        return await StatementAsync(unitId, from, to, format, userId, ct);
    }

    private async Task<ReportFile> StatementAsync(
        Guid unitId, DateOnly from, DateOnly to, ReportFormat format, Guid? onlyUserId, CancellationToken ct)
    {
        var ledgerUnit = await ledger.GetUnitAsync(unitId, ct);
        var unit = ledgerUnit.Unit;
        var opening = ledgerUnit.Entries.LastOrDefault(e => e.Date < from)?.Balance ?? 0;
        var period = ledgerUnit.Entries.Where(e => e.Date >= from && e.Date <= to).ToList();
        var closing = period.LastOrDefault()?.Balance ?? opening;
        var names = (await ResidentNamesAsync(ct, onlyUserId)).GetValueOrDefault(unitId);

        var movementRows = period.Select(e => new ReportRow(
            [e.Date, e.Description, e.Debit == 0 ? null : e.Debit, e.Credit == 0 ? null : e.Credit, e.Balance],
            Muted: e.Type is LedgerEntryType.AccrualReversal or LedgerEntryType.PaymentReversal)).ToList();
        var openRows = ledgerUnit.OpenItems.Select(i => new ReportRow(
            [i.Title, i.DueDate, i.Amount, i.Paid, i.Remaining, i.DaysOverdue, i.LateFeeDue])).ToList();

        var info = new List<ReportKeyValue>
        {
            new("Bağımsız bölüm", $"{unit.BlockName} / {unit.UnitNumber} ({UnitTypeLabel(unit.UnitType)})"),
        };
        if (!string.IsNullOrEmpty(names)) info.Add(new("Sakin(ler)", names));
        info.Add(new("Devreden bakiye", ReportFormatting.Money(opening)));
        info.Add(new("Dönem sonu bakiye", ReportFormatting.Money(closing)));

        var header = await headers.CreateAsync("Hesap ekstresi", ReportFormatting.Period(from, to), ct);
        var doc = new ReportDocument(header,
        [
            new ReportKeyValues(info),
            new ReportTable("Hesap hareketleri", MovementColumns, movementRows, EmptyText: "Bu dönemde hareket yok."),
            new ReportTable($"Açık kalemler ({ReportFormatting.Date(ledgerUnit.AsOf)} itibarıyla)", OpenItemColumns, openRows,
                EmptyText: "Açık kalem yok."),
            new ReportKeyValues([new("Bugün ödenmesi gereken", ReportFormatting.Money(ledgerUnit.DueNow))]),
            new ReportNote("Bakiye: artı tutar borç, eksi tutar avanstır (alacak)."),
        ]);
        return ReportRenderer.Render(doc, format,
            $"hesap-ekstresi-{ReportFormatting.Slug($"{unit.BlockName} {unit.UnitNumber}")}-{from:yyyy-MM-dd}_{to:yyyy-MM-dd}");
    }

    private static readonly ReportColumn[] CollectionColumns =
    [
        new("Makbuz no", ColumnKind.Integer, 0.9f),
        new("Tarih", ColumnKind.Date, 1),
        new("Bölüm", ColumnKind.Text, 1.2f),
        new("Ödeyen", ColumnKind.Text, 2),
        new("Yöntem", ColumnKind.Text, 1),
        new("Hesap", ColumnKind.Text, 1.2f),
        new("Durum", ColumnKind.Text, 1),
        new("Tutar", ColumnKind.Money, 1.1f),
    ];

    /// <summary>Dönemin tahsilatları; iptal edilenler ve iptal kayıtları işaretli, toplam net.</summary>
    public async Task<ReportFile> CollectionsAsync(
        DateOnly from, DateOnly to, Guid? accountId, PaymentMethod? method, ReportFormat format, CancellationToken ct)
    {
        // Hesap adı dökümde boş dönemde de yazılmalı; başka sitenin ya da silinmiş hesap 404 (gelir-gider tablosuyla aynı).
        string? accountName = null;
        if (accountId is { } id)
            accountName = (await accounts.ListAsync([id], ct)).GetValueOrDefault(id)?.Name
                ?? throw new NotFoundException("Hesap bulunamadı.");

        var list = await payments.QueryAllAsync(new PaymentListQuery(AccountId: accountId, From: from, To: to, Method: method), ct);
        // İptal kaydının kendi makbuz numarası yoktur; iptal ettiği tahsilatın numarası gösterilir (iptal aynı tarihlidir).
        var receipts = list.Where(p => p.ReceiptNo is not null).ToDictionary(p => p.Id, p => p.ReceiptNo);
        var rows = list.Select(p => new ReportRow(
            [
                p.ReceiptNo ?? (p.ReversalOfId is { } orig ? receipts.GetValueOrDefault(orig) : null), p.PaymentDate, $"{p.BlockName} / {p.UnitNumber}", p.PayerName, MethodLabel(p.Method),
                p.AccountName, StatusLabel(p.Status), p.Amount,
            ],
            Muted: p.Status != PaymentStatus.Active)).ToList();
        var total = new ReportRow(["Toplam (net)", null, null, null, null, null, null, list.Sum(p => p.Amount)]);

        var header = await headers.CreateAsync("Tahsilat dökümü", ReportFormatting.Period(from, to), ct);
        var sections = new List<ReportSection>();
        var filters = new List<ReportKeyValue>();
        if (accountName is not null) filters.Add(new("Hesap", accountName));
        if (method is { } m) filters.Add(new("Yöntem", MethodLabel(m)));
        if (filters.Count > 0) sections.Add(new ReportKeyValues(filters));
        sections.Add(new ReportTable(null, CollectionColumns, rows, total, "Bu dönemde tahsilat yok."));
        sections.Add(new ReportNote("İptal edilen tahsilat ve iptal kaydı birbirini sıfırlar; toplam nettir."));

        var doc = new ReportDocument(header, sections, Landscape: true);
        return ReportRenderer.Render(doc, format,
            $"tahsilat-dokumu-{ReportFormatting.Slug(header.SiteName)}-{from:yyyy-MM-dd}_{to:yyyy-MM-dd}");
    }

    private static string MethodLabel(PaymentMethod m) => m switch
    {
        PaymentMethod.Cash => "Nakit",
        PaymentMethod.BankTransfer => "Havale/EFT",
        PaymentMethod.CreditCard => "Kredi kartı",
        _ => "Diğer",
    };

    private static string StatusLabel(PaymentStatus s) => s switch
    {
        PaymentStatus.Reversed => "İptal edildi",
        PaymentStatus.Reversal => "İptal kaydı",
        _ => "Geçerli",
    };

    private static string UnitTypeLabel(string type) => type switch
    {
        "Apartment" => "Daire",
        "Shop" => "Dükkan",
        "Office" => "Ofis",
        "Storage" => "Depo",
        "Parking" => "Otopark",
        _ => "Diğer",
    };

    /// <summary>
    /// Bölüm başına güncel sakinler: "Ad (malik), Ad (kiracı)", malikler önce. <paramref name="onlyUserId"/> verilirse
    /// yalnızca o kullanıcı.
    /// </summary>
    private async Task<Dictionary<Guid, string>> ResidentNamesAsync(CancellationToken ct, Guid? onlyUserId = null)
    {
        if (tenant.SiteId is not { } siteId) return [];
        var members = (await memberships.ListMembersAsync(siteId, ct))
            .GroupBy(m => m.UserId).ToDictionary(g => g.Key, g => g.First().FullName);
        return (await residency.ListCurrentAsync(onlyUserId, ct))
            .GroupBy(r => r.UnitId)
            .ToDictionary(g => g.Key, g => string.Join(", ", g
                .GroupBy(r => r.UserId).Select(u => u.OrderByDescending(r => r.IsOwner).First())
                .OrderByDescending(r => r.IsOwner)
                .Select(r => $"{members.GetValueOrDefault(r.UserId) ?? "?"} ({(r.IsOwner ? "malik" : "kiracı")})")));
    }
}
