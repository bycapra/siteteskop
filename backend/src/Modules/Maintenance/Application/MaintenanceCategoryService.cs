using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Maintenance.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Maintenance.Application;

/// <summary>Arıza/talep kategorileri (site tanımlı; ilk kullanımda hazır liste eklenir).</summary>
public sealed class MaintenanceCategoryService(AppDbContext db, ITenantContext tenant)
{
    private static readonly SiteRole[] StaffRoles = [SiteRole.SiteManager, SiteRole.Accountant, SiteRole.Staff];
    private bool IsStaff => tenant.IsSuperAdmin || (tenant.Role is { } r && StaffRoles.Contains(r));

    /// <summary>Yönetim kadrosu tüm kategorileri, sakinler yalnızca aktif olanları görür.</summary>
    public async Task<IReadOnlyList<MaintenanceCategoryDto>> ListAsync(CancellationToken ct)
    {
        await MaintenanceDefaults.EnsureAsync(db, tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin."), ct);
        var q = db.Set<MaintenanceCategory>().AsNoTracking();
        if (!IsStaff) q = q.Where(c => c.IsActive);
        return await Project(q).ToListAsync(ct);
    }

    public async Task<MaintenanceCategoryDto> CreateAsync(MaintenanceCategoryRequest request, CancellationToken ct)
    {
        await EnsureUniqueAsync(request.Name, null, ct);
        var category = new MaintenanceCategory { Name = request.Name.Trim(), IsActive = request.IsActive, SortOrder = request.SortOrder };
        db.Add(category);
        await SaveAsync(ct);
        return await GetAsync(category.Id, ct);
    }

    public async Task<MaintenanceCategoryDto> UpdateAsync(Guid id, MaintenanceCategoryRequest request, CancellationToken ct)
    {
        var category = await db.Set<MaintenanceCategory>().FirstOrDefaultAsync(c => c.Id == id, ct)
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
        var category = await db.Set<MaintenanceCategory>().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Kategori bulunamadı.");
        if (await db.Set<MaintenanceRequest>().AnyAsync(r => r.CategoryId == id, ct))
            throw new ConflictException("Kullanılmış kategori silinemez; pasife alabilirsiniz.");
        db.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    private async Task<MaintenanceCategoryDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.Set<MaintenanceCategory>().AsNoTracking().Where(c => c.Id == id)).SingleAsync(ct);

    private IQueryable<MaintenanceCategoryDto> Project(IQueryable<MaintenanceCategory> q) =>
        q.OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new MaintenanceCategoryDto(c.Id, c.Name, c.IsActive, c.SortOrder,
                db.Set<MaintenanceRequest>().Any(r => r.CategoryId == c.Id)));

    private async Task EnsureUniqueAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var n = name.Trim().ToLower();
        if (await db.Set<MaintenanceCategory>().AnyAsync(c => c.Name.ToLower() == n && c.Id != exceptId, ct))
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
/// Site ilk kez arıza/talep kategorilerini istediğinde hazır listeyi ekler; site hiç kategori oluşturmamışsa
/// (silinmişler dahil). Silinen kategori geri gelmez.
/// </summary>
internal static class MaintenanceDefaults
{
    public static readonly string[] Categories =
    [
        "Elektrik", "Su / tesisat", "Asansör", "Isıtma / doğalgaz", "Temizlik", "Bahçe / peyzaj", "Güvenlik",
        "Otopark", "Çatı / cephe", "Ortak alan", "Gürültü / komşuluk", "Öneri / istek", "Diğer",
    ];

    public static async Task EnsureAsync(AppDbContext db, Guid siteId, CancellationToken ct)
    {
        // Silinmişler dahil, yalnızca bu site (IgnoreQueryFilters tüm filtreleri kapatır).
        if (await db.Set<MaintenanceCategory>().IgnoreQueryFilters().AnyAsync(c => c.SiteId == siteId, ct))
            return;

        var order = 0;
        foreach (var name in Categories)
            db.Add(new MaintenanceCategory { SiteId = siteId, Name = name, SortOrder = order += 10 });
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
