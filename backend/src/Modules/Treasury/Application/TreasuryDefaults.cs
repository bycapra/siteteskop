using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Treasury.Application;

/// <summary>
/// Site ilk kez kasa/banka ekranına veya tahsilata geldiğinde varsayılan "Kasa" hesabını ve hazır kategori listesini
/// oluşturur. Kategoriler, site hiç kategori oluşturmamışsa (silinmişler dahil) eklenir; silinen kategori geri gelmez.
/// </summary>
internal static class TreasuryDefaults
{
    public const string DefaultAccountName = "Kasa";

    public static readonly string[] ExpenseCategories =
    [
        "Elektrik", "Su", "Doğalgaz / yakıt", "Personel", "Temizlik", "Bakım-onarım", "Asansör", "Bahçe / peyzaj",
        "Güvenlik", "Sigorta", "Yönetim gideri", "Banka masrafı", "Kırtasiye", "Diğer gider",
    ];

    public static readonly string[] IncomeCategories =
    [
        "Mevduat faizi", "Ortak alan kirası", "Reklam geliri", "Diğer gelir",
    ];

    public static async Task EnsureAsync(AppDbContext db, Guid siteId, CancellationToken ct)
    {
        var hasAccount = await db.Set<CashAccount>().AnyAsync(ct);
        // Silinmişler dahil: kullanıcı bütün kategorileri silse bile liste yeniden eklenmesin. Yalnızca bu site.
        var hasCategory = await db.Set<CashCategory>().IgnoreQueryFilters().AnyAsync(c => c.SiteId == siteId, ct);
        if (hasAccount && hasCategory) return;

        if (!hasAccount)
            db.Add(new CashAccount { Name = DefaultAccountName, Type = CashAccountType.Cash, IsDefault = true });
        if (!hasCategory)
        {
            var order = 0;
            foreach (var name in ExpenseCategories)
                db.Add(new CashCategory { Kind = CashEntryKind.Expense, Name = name, SortOrder = order += 10 });
            order = 0;
            foreach (var name in IncomeCategories)
                db.Add(new CashCategory { Kind = CashEntryKind.Income, Name = name, SortOrder = order += 10 });
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Aynı anda başka bir istek oluşturdu (benzersiz indeks); onunki geçerli.
            db.ChangeTracker.Clear();
        }
    }
}
