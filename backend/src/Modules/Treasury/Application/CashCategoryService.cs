using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Treasury.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;

namespace Siteteskop.Modules.Treasury.Application;

/// <summary>Gelir/gider kategorileri (site tanımlı; ilk kullanımda hazır liste eklenir).</summary>
public sealed class CashCategoryService(AppDbContext db, ITenantContext tenant)
{
    public async Task<IReadOnlyList<CashCategoryDto>> ListAsync(CashEntryKind? kind, CancellationToken ct)
    {
        await TreasuryDefaults.EnsureAsync(db, tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin."), ct);
        var q = db.Set<CashCategory>().AsNoTracking();
        if (kind is { } k) q = q.Where(c => c.Kind == k);
        return await Project(q).ToListAsync(ct);
    }

    public async Task<CashCategoryDto> CreateAsync(CashCategoryRequest request, CancellationToken ct)
    {
        await EnsureUniqueAsync(request.Kind, request.Name, null, ct);
        var category = new CashCategory { Kind = request.Kind, Name = request.Name.Trim(), IsActive = request.IsActive, SortOrder = request.SortOrder };
        db.Add(category);
        await SaveAsync(ct);
        return await GetAsync(category.Id, ct);
    }

    public async Task<CashCategoryDto> UpdateAsync(Guid id, CashCategoryRequest request, CancellationToken ct)
    {
        var category = await db.Set<CashCategory>().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Kategori bulunamadı.");
        if (category.Kind != request.Kind && await db.Set<CashEntry>().AnyAsync(e => e.CategoryId == id, ct))
            throw new ConflictException("Kullanılmış kategorinin türü (gelir/gider) değiştirilemez.");
        await EnsureUniqueAsync(request.Kind, request.Name, id, ct);

        category.Kind = request.Kind;
        category.Name = request.Name.Trim();
        category.IsActive = request.IsActive;
        category.SortOrder = request.SortOrder;
        await SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var category = await db.Set<CashCategory>().FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Kategori bulunamadı.");
        if (await db.Set<CashEntry>().AnyAsync(e => e.CategoryId == id, ct))
            throw new ConflictException("Kullanılmış kategori silinemez; pasife alabilirsiniz.");
        db.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    private async Task<CashCategoryDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.Set<CashCategory>().AsNoTracking().Where(c => c.Id == id)).SingleAsync(ct);

    private IQueryable<CashCategoryDto> Project(IQueryable<CashCategory> q) =>
        q.OrderBy(c => c.Kind).ThenBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new CashCategoryDto(c.Id, c.Kind, c.Name, c.IsActive, c.SortOrder,
                db.Set<CashEntry>().Any(e => e.CategoryId == c.Id)));

    private async Task EnsureUniqueAsync(CashEntryKind kind, string name, Guid? exceptId, CancellationToken ct)
    {
        var n = name.Trim().ToLower();
        if (await db.Set<CashCategory>().AnyAsync(c => c.Kind == kind && c.Name.ToLower() == n && c.Id != exceptId, ct))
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
