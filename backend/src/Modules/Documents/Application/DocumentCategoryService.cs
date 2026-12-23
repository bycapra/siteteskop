using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Documents.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Documents.Application;

/// <summary>Belge kategorileri (site tanımlı; ilk kullanımda hazır liste eklenir).</summary>
public sealed class DocumentCategoryService(AppDbContext db, ITenantContext tenant)
{
    /// <summary>
    /// Yönetici ve muhasebeci tüm kategorileri görür. Diğer üyelere yalnızca görebildikleri belgesi olan kategoriler
    /// döner: boş görünen "Sözleşmeler" kategorisi gizli bir belge olduğunu ele vermesin.
    /// </summary>
    public async Task<IReadOnlyList<DocumentCategoryDto>> ListAsync(CancellationToken ct)
    {
        await DocumentDefaults.EnsureAsync(db, tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin."), ct);
        var q = db.Set<DocumentCategory>().AsNoTracking();
        if (!DocumentAccess.SeesAll(tenant))
        {
            var visible = db.VisibleDocuments(tenant);
            q = q.Where(c => visible.Any(d => d.CategoryId == c.Id));
        }
        return await Project(q).ToListAsync(ct);
    }

    public async Task<DocumentCategoryDto> CreateAsync(DocumentCategoryRequest request, CancellationToken ct)
    {
        await EnsureUniqueAsync(request.Name, null, ct);
        var category = new DocumentCategory { Name = request.Name.Trim(), IsActive = request.IsActive, SortOrder = request.SortOrder };
        db.Add(category);
        await SaveAsync(ct);
        return await GetAsync(category.Id, ct);
    }

    public async Task<DocumentCategoryDto> UpdateAsync(Guid id, DocumentCategoryRequest request, CancellationToken ct)
    {
        var category = await db.Set<DocumentCategory>().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Kategori bulunamadı.");
        await EnsureUniqueAsync(request.Name, id, ct);
        category.Name = request.Name.Trim();
        category.IsActive = request.IsActive;
        category.SortOrder = request.SortOrder;
        await SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var category = await db.Set<DocumentCategory>().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Kategori bulunamadı.");
        if (await db.Set<Document>().AnyAsync(r => r.CategoryId == id, ct))
            throw new ConflictException("Kullanılmış kategori silinemez; pasife alabilirsiniz.");
        db.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    private async Task<DocumentCategoryDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.Set<DocumentCategory>().AsNoTracking().Where(c => c.Id == id)).SingleAsync(ct);

    private IQueryable<DocumentCategoryDto> Project(IQueryable<DocumentCategory> q) =>
        q.OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new DocumentCategoryDto(c.Id, c.Name, c.IsActive, c.SortOrder,
                db.Set<Document>().Any(r => r.CategoryId == c.Id)));

    private async Task EnsureUniqueAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var n = name.Trim().ToLower();
        if (await db.Set<DocumentCategory>().AnyAsync(c => c.Name.ToLower() == n && c.Id != exceptId, ct))
            throw new ConflictException("Bu adla bir kategori zaten var.");
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("Bu adla bir kategori zaten var.");
        }
    }
}

/// <summary>
/// Site ilk kez belge kategorilerini istediğinde hazır listeyi ekler; site hiç kategori oluşturmamışsa
/// (silinmişler dahil). Silinen kategori geri gelmez.
/// </summary>
internal static class DocumentDefaults
{
    public static readonly string[] Categories =
    [
        "Yönetim planı", "Genel kurul", "Karar defteri", "Sözleşmeler", "Sigorta", "Proje ve ruhsat", "Diğer",
    ];

    public static async Task EnsureAsync(AppDbContext db, Guid siteId, CancellationToken ct)
    {
        // Silinmişler dahil, yalnızca bu site (IgnoreQueryFilters tüm filtreleri kapatır).
        if (await db.Set<DocumentCategory>().IgnoreQueryFilters().AnyAsync(c => c.SiteId == siteId, ct))
            return;

        var order = 0;
        foreach (var name in Categories)
            db.Add(new DocumentCategory { SiteId = siteId, Name = name, SortOrder = order += 10 });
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
