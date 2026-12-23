using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Modules.Documents.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Files;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Documents.Application;

/// <summary>Belge görünürlük kuralının tek kaynağı: liste, ayrıntı, indirme ve kategori listesi bunu kullanır.</summary>
internal static class DocumentAccess
{
    /// <summary>"Sadece yönetim" belgelerini yönetici, muhasebeci ve sistem yöneticisi görür; görevli görmez.</summary>
    public static bool SeesAll(ITenantContext tenant) =>
        tenant.IsSuperAdmin || tenant.Role is SiteRole.SiteManager or SiteRole.Accountant;

    public static IQueryable<Document> VisibleDocuments(this AppDbContext db, ITenantContext tenant)
    {
        var q = db.Set<Document>().AsNoTracking();
        return SeesAll(tenant) ? q : q.Where(d => d.Visibility == DocumentVisibility.Residents);
    }
}

/// <summary>Belge arşivi. Kullanıcının göremediği belge, var olduğu belli olmasın diye 404 döner.</summary>
public sealed class DocumentService(AppDbContext db, ITenantContext tenant, IFileStorage files)
{
    private Guid SiteId => tenant.SiteId ?? throw new ForbiddenException("Önce bir site seçin.");

    public async Task<PagedResult<DocumentDto>> ListAsync(DocumentListQuery query, CancellationToken ct)
    {
        var page = new PageQuery(query.Page, query.PageSize);
        var q = db.VisibleDocuments(tenant);
        if (query.CategoryId is { } categoryId)
            q = q.Where(d => d.CategoryId == categoryId);
        if (query.Visibility is { } visibility)
            q = q.Where(d => d.Visibility == visibility);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{Nfc(query.Search)}%";
            q = q.Where(d => EF.Functions.ILike(d.Title, pattern) || EF.Functions.ILike(d.FileName, pattern)
                             || (d.Description != null && EF.Functions.ILike(d.Description, pattern)));
        }

        var total = await q.CountAsync(ct);
        var items = await Project(q.OrderByDescending(d => d.DocumentDate).ThenByDescending(d => d.CreatedAt).ThenBy(d => d.Id)
            .Skip(page.Skip).Take(page.SafePageSize)).ToListAsync(ct);
        return new PagedResult<DocumentDto>(items, total, page.SafePage, page.SafePageSize);
    }

    public async Task<DocumentDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.VisibleDocuments(tenant).Where(d => d.Id == id)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Belge bulunamadı.");

    public async Task<(Stream Content, string ContentType, string FileName)> OpenFileAsync(Guid id, CancellationToken ct)
    {
        var doc = await db.VisibleDocuments(tenant).FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException("Belge bulunamadı.");
        var stream = await files.OpenReadAsync(doc.StorageKey, ct) ?? throw new NotFoundException("Dosya bulunamadı.");
        return (stream, doc.ContentType, doc.FileName);
    }

    public async Task<DocumentDto> CreateAsync(DocumentRequest request, IFormFileCollection upload, CancellationToken ct)
    {
        if (upload.Count > 1)
            throw new AppValidationException("files", "Tek dosya seçin.");
        var (file, name, type) = UploadRules.Prepare(upload)[0];
        await EnsureCategoryAsync(request.CategoryId, null, ct);

        await using var stream = file.OpenReadStream();
        var key = await files.SaveAsync(SiteId, stream, ct);
        var doc = new Document { FileName = Nfc(name), ContentType = type, Size = file.Length, StorageKey = key };
        Apply(doc, request);
        db.Add(doc);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await files.DeleteAsync(key, CancellationToken.None);
            throw;
        }
        return await GetAsync(doc.Id, ct);
    }

    public async Task<DocumentDto> UpdateAsync(Guid id, DocumentRequest request, CancellationToken ct)
    {
        var doc = await FindAsync(id, ct);
        await EnsureCategoryAsync(request.CategoryId, doc.CategoryId, ct);
        Apply(doc, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        db.Remove(await FindAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ yardımcılar

    /// <summary>Yazma uçları yalnızca tüm belgeleri görebilen rollere açıktır; burada ayrıca görünürlük süzülmez.</summary>
    private async Task<Document> FindAsync(Guid id, CancellationToken ct) =>
        await db.Set<Document>().FirstOrDefaultAsync(d => d.Id == id, ct)
        ?? throw new NotFoundException("Belge bulunamadı.");

    /// <summary>Kategori bu sitede olmalı; pasif kategori yalnızca belgenin zaten bulunduğu kategoriyse kabul edilir.</summary>
    private async Task EnsureCategoryAsync(Guid categoryId, Guid? currentId, CancellationToken ct)
    {
        var category = await db.Set<DocumentCategory>().AsNoTracking().FirstOrDefaultAsync(c => c.Id == categoryId, ct)
            ?? throw new AppValidationException("categoryId", "Kategori bulunamadı.");
        if (!category.IsActive && categoryId != currentId)
            throw new AppValidationException("categoryId", "Pasif kategori seçilemez.");
    }

    /// <summary>
    /// macOS dosya adları ayrışık Unicode (NFD: "o" + noktalar) gelebilir; ekranda aynı görünür ama arama eşleşmez.
    /// Saklanan metin ve arama hep birleşik biçimdedir (NFC).
    /// </summary>
    private static string Nfc(string text) => text.Trim().Normalize(NormalizationForm.FormC);

    private static void Apply(Document doc, DocumentRequest request)
    {
        doc.Title = Nfc(request.Title!);
        doc.CategoryId = request.CategoryId;
        doc.DocumentDate = request.DocumentDate!.Value;
        doc.Description = string.IsNullOrWhiteSpace(request.Description) ? null : Nfc(request.Description);
        doc.Visibility = request.Visibility;
    }

    private IQueryable<DocumentDto> Project(IQueryable<Document> q) =>
        q.Select(d => new DocumentDto(d.Id, d.Title, d.CategoryId,
            db.Set<DocumentCategory>().Where(c => c.Id == d.CategoryId).Select(c => c.Name).First(),
            d.DocumentDate, d.Description, d.Visibility, d.FileName, d.ContentType, d.Size, d.CreatedAt));
}
